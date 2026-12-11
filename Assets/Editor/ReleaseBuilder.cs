using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Tools > AniGame > Release Builder: makes a new version of the game for players.
///   1. raises the version (patch 1.0.1 / minor 1.1.0 / major 2.0.0, or keeps it),
///   2. builds the Windows game (x64) into Builds/Windows/&lt;version&gt;,
///   3. writes an Inno Setup script and, when Inno Setup 6 is installed, compiles Releases/AniGame_Setup_&lt;version&gt;.exe.
/// Players run the newest Setup.exe: it finds the installed game (same AppId), asks to close it if it is running,
/// replaces the files in the same folder and keeps the save (saves live in AppData\LocalLow, never in the game folder).
/// </summary>
public static class ReleaseBuilder
{
    /// <summary>NEVER change this: it is how a newer Setup.exe recognises the installed game and updates it.</summary>
    public const string AppGuid = "A5B15071-CE69-4712-8203-D6D9D5549B7E";
    public const string ExeName = "AniGame.exe";

    public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    public static string BuildsRoot => Path.Combine(ProjectRoot, "Builds", "Windows");
    public static string ReleasesRoot => Path.Combine(ProjectRoot, "Releases");
    public static string BuildFolder(string version) => Path.Combine(BuildsRoot, version);
    public static string SetupPath(string version) => Path.Combine(ReleasesRoot, $"AniGame_Setup_{version}.exe");
    public static string IssPath(string version) => Path.Combine(ReleasesRoot, "installer", $"AniGame_{version}.iss");

    public static string Publisher
    {
        get => EditorPrefs.GetString("AniGame.Release.Publisher", PlayerSettings.companyName == "DefaultCompany" ? "AniGame" : PlayerSettings.companyName);
        set => EditorPrefs.SetString("AniGame.Release.Publisher", value);
    }

    public static string CustomIscc
    {
        get => EditorPrefs.GetString("AniGame.Release.ISCC", "");
        set => EditorPrefs.SetString("AniGame.Release.ISCC", value);
    }

    // =============================================================== versions

    public enum Bump { Same, Patch, Minor, Major }

    /// <summary>"1.0" -> "1.0.0"; anything odd -> "1.0.0".</summary>
    public static string Normalize(string v)
    {
        var parts = (v ?? "").Split('.').Select(p => int.TryParse(p.Trim(), out int n) ? Math.Max(0, n) : 0).ToList();
        while (parts.Count < 3) parts.Add(0);
        return $"{parts[0]}.{parts[1]}.{parts[2]}";
    }

    public static string Bumped(string v, Bump bump)
    {
        var p = Normalize(v).Split('.').Select(int.Parse).ToArray();
        switch (bump)
        {
            case Bump.Patch: p[2]++; break;
            case Bump.Minor: p[1]++; p[2] = 0; break;
            case Bump.Major: p[0]++; p[1] = 0; p[2] = 0; break;
        }
        return $"{p[0]}.{p[1]}.{p[2]}";
    }

    public static string CurrentVersion => Normalize(PlayerSettings.bundleVersion);

    // =============================================================== build

    /// <summary>Builds the game (and the Setup.exe when Inno Setup is installed). Returns a report line.</summary>
    public static string Build(Bump bump, bool makeSetup)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "release: stop Play mode first";
        if (EditorApplication.isCompiling) return "release: wait for the scripts to finish compiling";
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(Path.Combine(ProjectRoot, s.path))).Select(s => s.path).ToArray();
        if (scenes.Length == 0) return "release: no scenes in the build settings (Tools > AniGame > Steps > Build Scenes)";

        string oldVersion = CurrentVersion;
        string version = Bumped(oldVersion, bump);
        PlayerSettings.bundleVersion = version;
        PlayerSettings.forceSingleInstance = true;  // a second copy of the game can't start
        PlayerSettings.runInBackground = true;
        AssetDatabase.SaveAssets();

        string folder = BuildFolder(version);
        if (Directory.Exists(folder))
        {
            try { Directory.Delete(folder, true); }
            catch (Exception ex) { return $"release: could not clear {folder} ({ex.Message}). Is that build still running?"; }
        }
        Directory.CreateDirectory(folder);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(folder, ExeName),
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };
        var sw = Stopwatch.StartNew();
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var sum = report.summary;
        if (sum.result != BuildResult.Succeeded)
        {
            if (bump != Bump.Same) PlayerSettings.bundleVersion = oldVersion; // a failed build doesn't use up a version number
            var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Take(8);
            return $"release: BUILD FAILED ({sum.result}, {sum.totalErrors} errors) - version stays {PlayerSettings.bundleVersion}.\n  " + string.Join("\n  ", errors);
        }
        // Unity's debug-symbol folders are not for players
        foreach (var d in Directory.GetDirectories(folder).Where(d => d.EndsWith("_DoNotShip") || d.EndsWith("_ButDontShipItWithYourGame")))
            try { Directory.Delete(d, true); } catch { }
        WriteLegalFiles(folder);

        string line = $"release: AniGame {version} built in {sw.Elapsed.TotalMinutes:0.0} min ({sum.totalSize / (1024f * 1024f):0} MB) -> {folder}";
        File.WriteAllText(Path.Combine(ReleasesRoot.EnsureDir(), "latest_build.txt"), version);
        if (makeSetup) line += "\n" + MakeSetup(version);
        return line;
    }

    static string EnsureDir(this string path) { Directory.CreateDirectory(path); return path; }

    // =============================================================== installer

    /// <summary>The version of the newest build in Builds/Windows (or null).</summary>
    public static string LatestBuiltVersion()
    {
        if (!Directory.Exists(BuildsRoot)) return null;
        return Directory.GetDirectories(BuildsRoot)
            .Where(d => File.Exists(Path.Combine(d, ExeName)))
            .Select(Path.GetFileName)
            .OrderByDescending(v => Version.TryParse(v, out var x) ? x : new Version(0, 0))
            .FirstOrDefault();
    }

    static string cachedIscc;
    static string cachedFor;
    static double cachedAt = -100;

    /// <summary>ISCC.exe of Inno Setup 6 (null = not found). Looks at: the ISCC.exe path set in the window (a file or
    /// its folder), the Program Files folders, Inno Setup's install location in the Windows registry (any drive or
    /// folder), PATH, and common folders on every drive (X:\Inno Setup 6, X:\App\..., X:\Apps\..., X:\Programs\...).
    /// A path found automatically is remembered. Cached for a few seconds (the window asks on every repaint).</summary>
    public static string FindIscc()
    {
        string custom = CustomIscc ?? "";
        if (cachedFor == custom && EditorApplication.timeSinceStartup - cachedAt < 5 && (cachedIscc == null || File.Exists(cachedIscc)))
            return cachedIscc;
        cachedFor = custom;
        cachedAt = EditorApplication.timeSinceStartup;
        cachedIscc = SearchIscc(custom);
        if (cachedIscc != null && string.IsNullOrEmpty(custom)) { CustomIscc = cachedIscc; cachedFor = cachedIscc; }
        return cachedIscc;
    }

    static string SearchIscc(string custom)
    {
        string AsExe(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return null;
            p = p.Trim().Trim('"');
            try
            {
                if (Directory.Exists(p)) p = Path.Combine(p, "ISCC.exe");
                return File.Exists(p) ? Path.GetFullPath(p) : null;
            }
            catch { return null; }
        }
        var tried = new List<string>
        {
            custom,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Inno Setup 6"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Inno Setup 6"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Inno Setup 6"),
        };
        foreach (var p in tried) { var e = AsExe(p); if (e != null) return e; }
        foreach (var p in RegistryInnoFolders()) { var e = AsExe(p); if (e != null) return e; }
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)) { var e = AsExe(dir); if (e != null) return e; }
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed) continue;
                string root = drive.RootDirectory.FullName;
                foreach (var sub in new[] { "Inno Setup 6", "App\\Inno Setup 6", "Apps\\Inno Setup 6", "Programs\\Inno Setup 6", "Program Files\\Inno Setup 6", "Program Files (x86)\\Inno Setup 6", "Tools\\Inno Setup 6" })
                {
                    var e = AsExe(Path.Combine(root, sub));
                    if (e != null) return e;
                }
            }
        }
        catch { }
        return null;
    }

    /// <summary>Inno Setup's install folders from its uninstall entries (machine and per-user installs), read with reg.exe.</summary>
    static IEnumerable<string> RegistryInnoFolders()
    {
        if (Application.platform != RuntimePlatform.WindowsEditor) yield break;
        string[] keys =
        {
            @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
            @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
            @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1",
        };
        foreach (var key in keys)
        {
            string output = "";
            try
            {
                var psi = new ProcessStartInfo("reg", $"query \"{key}\" /v InstallLocation")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                };
                using (var p = Process.Start(psi))
                {
                    output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                }
            }
            catch { }
            foreach (var line in output.Split('\n'))
            {
                int at = line.IndexOf("REG_SZ", StringComparison.Ordinal);
                if (at >= 0) yield return line.Substring(at + 6).Trim();
            }
        }
    }

    /// <summary>Writes the Inno Setup script for a build and compiles it when Inno Setup 6 is installed.</summary>
    // =============================================================== Terms, Rules, Privacy, Credits (Dec 2026)
    const string LegalFolder = "Assets/Resources/Legal";
    static readonly (string page, string file)[] LegalFiles =
    {
        ("terms", "AniGame - Terms of Service.txt"), ("rules", "AniGame - Rules.txt"),
        ("privacy", "AniGame - Privacy.txt"), ("credits", "AniGame - Credits.txt"),
    };

    /// <summary>Copies the texts next to AniGame.exe (Windows line endings) so players can read them without the game.</summary>
    static void WriteLegalFiles(string buildFolder)
    {
        foreach (var (page, file) in LegalFiles)
        {
            string src = Path.Combine(LegalFolder, page + ".txt");
            if (!File.Exists(src)) continue;
            string text = File.ReadAllText(src).Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(Path.Combine(buildFolder, file), text, new UTF8Encoding(true));
        }
    }

    /// <summary>The installer's licence page: Terms + Rules + Privacy in one file (the player must accept to install).</summary>
    static string LicenseFile(string version)
    {
        var sb = new StringBuilder();
        foreach (var page in new[] { "terms", "rules", "privacy" })
        {
            string src = Path.Combine(LegalFolder, page + ".txt");
            if (!File.Exists(src)) continue;
            if (sb.Length > 0) sb.AppendLine().AppendLine(new string('=', 60)).AppendLine();
            sb.Append(File.ReadAllText(src).Replace("\r\n", "\n"));
        }
        if (sb.Length == 0) return null;
        string path = Path.Combine(Path.GetDirectoryName(IssPath(version)), $"AniGame_Terms_{version}.txt");
        File.WriteAllText(path, sb.ToString().Replace("\n", "\r\n"), new UTF8Encoding(true));
        return Path.GetFullPath(path);
    }

    public static string MakeSetup(string version)
    {
        string folder = BuildFolder(version);
        if (!File.Exists(Path.Combine(folder, ExeName))) return $"setup: no build of {version} in {folder} - build the game first";
        WriteLegalFiles(folder); // older builds get them too
        string iss = IssPath(version);
        Directory.CreateDirectory(Path.GetDirectoryName(iss));
        File.WriteAllText(iss, InnoScript(version, folder, LicenseFile(version)), new UTF8Encoding(true));

        string iscc = FindIscc();
        if (iscc == null)
            return $"setup: installer script written ({iss}), but Inno Setup 6 is not installed. Install it (free: jrsoftware.org/isdl.php), then press MAKE SETUP (or open the .iss in Inno Setup and press Compile).";

        try
        {
            var psi = new ProcessStartInfo(iscc, $"/Q \"{iss}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(10 * 60 * 1000);
                if (p.ExitCode != 0) return $"setup: Inno Setup failed (exit {p.ExitCode}): {output.Trim()}";
            }
        }
        catch (Exception ex) { return "setup: could not run Inno Setup: " + ex.Message; }
        string setup = SetupPath(version);
        return File.Exists(setup)
            ? $"setup: {setup} ({new FileInfo(setup).Length / (1024f * 1024f):0} MB) - give this file to players; running it installs or updates the game"
            : "setup: Inno Setup finished but the Setup.exe was not found in " + ReleasesRoot;
    }

    static string InnoScript(string version, string buildFolder, string licenseFile = null)
    {
        string publisher = Publisher.Replace("\"", "");
        string verInfo = version + ".0";
        var sb = new StringBuilder();
        sb.AppendLine("; AniGame installer - written by Tools > AniGame > Release Builder. Compile with Inno Setup 6.");
        sb.AppendLine("; A newer Setup.exe finds the installed game by AppId, closes it if needed and replaces it in the same folder.");
        sb.AppendLine("; The save is NOT here: it lives in %USERPROFILE%\\AppData\\LocalLow\\" + PlayerSettings.companyName + "\\" + PlayerSettings.productName + ", so updates and uninstalls keep it.");
        sb.AppendLine($"#define AppGuid \"{AppGuid}\"");
        sb.AppendLine($"#define AppVer \"{version}\"");
        sb.AppendLine($"#define BuildDir \"{buildFolder}\"");
        sb.AppendLine();
        sb.AppendLine("[Setup]");
        sb.AppendLine("AppId={{{#AppGuid}}");
        sb.AppendLine("AppName=AniGame");
        sb.AppendLine("AppVersion={#AppVer}");
        sb.AppendLine("AppVerName=AniGame {#AppVer}");
        sb.AppendLine($"AppPublisher={publisher}");
        sb.AppendLine("DefaultDirName={localappdata}\\Programs\\AniGame");
        sb.AppendLine("UsePreviousAppDir=yes");
        sb.AppendLine("DisableDirPage=auto");
        sb.AppendLine("DefaultGroupName=AniGame");
        sb.AppendLine("DisableProgramGroupPage=yes");
        sb.AppendLine("PrivilegesRequired=lowest");
        sb.AppendLine($"OutputDir={ReleasesRoot}");
        sb.AppendLine("OutputBaseFilename=AniGame_Setup_{#AppVer}");
        sb.AppendLine("Compression=lzma2/max");
        sb.AppendLine("SolidCompression=yes");
        sb.AppendLine("WizardStyle=modern");
        if (!string.IsNullOrEmpty(licenseFile)) sb.AppendLine($"LicenseFile={licenseFile}"); // Terms + Rules + Privacy: accept to install
        sb.AppendLine($"AppContact=Discord {Legal.Discord}");
        sb.AppendLine("AppComments=A free, unofficial fan game made for learning. Not affiliated with Anigame or Discord.");
        string icon = Path.GetFullPath(GameIconSetup.IcoFile);   // the Spire icon (Tools > AniGame > Apply Game Icon)
        if (File.Exists(icon)) sb.AppendLine($"SetupIconFile={icon}");
        sb.AppendLine("ArchitecturesAllowed=x64compatible");
        sb.AppendLine("ArchitecturesInstallIn64BitMode=x64compatible");
        sb.AppendLine($"UninstallDisplayIcon={{app}}\\{ExeName}");
        sb.AppendLine("UninstallDisplayName=AniGame");
        sb.AppendLine($"AppMutex={GameInstance.MutexName}");
        sb.AppendLine("CloseApplications=yes");
        sb.AppendLine("RestartApplications=no");
        sb.AppendLine($"VersionInfoVersion={verInfo}");
        sb.AppendLine("VersionInfoProductName=AniGame");
        sb.AppendLine();
        sb.AppendLine("[Languages]");
        sb.AppendLine("Name: \"english\"; MessagesFile: \"compiler:Default.isl\"");
        sb.AppendLine();
        sb.AppendLine("[Tasks]");
        sb.AppendLine("Name: \"desktopicon\"; Description: \"{cm:CreateDesktopIcon}\"; GroupDescription: \"{cm:AdditionalIcons}\"");
        sb.AppendLine();
        sb.AppendLine("[InstallDelete]");
        sb.AppendLine("; the old version's game data goes first, so files removed from the game don't linger");
        sb.AppendLine("Type: filesandordirs; Name: \"{app}\\AniGame_Data\"");
        sb.AppendLine("Type: filesandordirs; Name: \"{app}\\MonoBleedingEdge\"");
        sb.AppendLine();
        sb.AppendLine("[Files]");
        sb.AppendLine("Source: \"{#BuildDir}\\*\"; DestDir: \"{app}\"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: \"*_DoNotShip,*_ButDontShipItWithYourGame\"");
        sb.AppendLine();
        sb.AppendLine("[Icons]");
        sb.AppendLine($"Name: \"{{group}}\\AniGame\"; Filename: \"{{app}}\\{ExeName}\"");
        sb.AppendLine($"Name: \"{{autodesktop}}\\AniGame\"; Filename: \"{{app}}\\{ExeName}\"; Tasks: desktopicon");
        sb.AppendLine();
        sb.AppendLine("[Run]");
        sb.AppendLine($"Filename: \"{{app}}\\{ExeName}\"; Description: \"{{cm:LaunchProgram,AniGame}}\"; Flags: nowait postinstall skipifsilent");
        sb.AppendLine();
        sb.AppendLine("[Code]");
        sb.AppendLine("// Warns before installing an OLDER version over a newer one.");
        sb.AppendLine("function NextPart(var S: String): Integer;");
        sb.AppendLine("var P: Integer;");
        sb.AppendLine("begin");
        sb.AppendLine("  P := Pos('.', S);");
        sb.AppendLine("  if P = 0 then begin Result := StrToIntDef(S, 0); S := ''; end");
        sb.AppendLine("  else begin Result := StrToIntDef(Copy(S, 1, P - 1), 0); Delete(S, 1, P); end;");
        sb.AppendLine("end;");
        sb.AppendLine();
        sb.AppendLine("function CompareVer(A, B: String): Integer;");
        sb.AppendLine("var I, X, Y: Integer;");
        sb.AppendLine("begin");
        sb.AppendLine("  Result := 0;");
        sb.AppendLine("  for I := 1 to 4 do");
        sb.AppendLine("  begin");
        sb.AppendLine("    X := NextPart(A); Y := NextPart(B);");
        sb.AppendLine("    if X <> Y then begin if X > Y then Result := 1 else Result := -1; Exit; end;");
        sb.AppendLine("  end;");
        sb.AppendLine("end;");
        sb.AppendLine();
        sb.AppendLine("function InitializeSetup(): Boolean;");
        sb.AppendLine("var Installed, Key: String;");
        sb.AppendLine("begin");
        sb.AppendLine("  Result := True;");
        sb.AppendLine("  Key := 'Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\{' + '{#AppGuid}' + '}_is1';");
        sb.AppendLine("  if RegQueryStringValue(HKCU, Key, 'DisplayVersion', Installed) or RegQueryStringValue(HKLM, Key, 'DisplayVersion', Installed) then");
        sb.AppendLine("    if CompareVer('{#AppVer}', Installed) < 0 then");
        sb.AppendLine("      Result := MsgBox('AniGame ' + Installed + ' is already installed, which is NEWER than this setup ({#AppVer}).' + #13#10#13#10 +");
        sb.AppendLine("        'Install the older version anyway? Your save is kept either way.', mbConfirmation, MB_YESNO) = IDYES;");
        sb.AppendLine("end;");
        return sb.ToString();
    }
}

/// <summary>The Release Builder window.</summary>
public class ReleaseBuilderWindow : EditorWindow
{
    bool makeSetup = true;
    string message = "";
    Vector2 scroll;
    GUIStyle rich;

    [MenuItem("Tools/AniGame/Release Builder")]
    static void Open() => GetWindow<ReleaseBuilderWindow>("Release Builder").minSize = new Vector2(620, 460);

    void OnGUI()
    {
        if (rich == null) rich = new GUIStyle(EditorStyles.label) { richText = true, wordWrap = true };
        EditorGUILayout.HelpBox(
            "Makes a new version for players: raises the version, builds the Windows game and packs it into one Setup.exe (Inno Setup 6, free).\n" +
            "Players just run the newest Setup.exe: it finds their installed AniGame, asks them to close it if it is running, replaces it in the same folder and keeps their save " +
            "(saves live in AppData\\LocalLow, not in the game folder; a save from an older version is kept and updated).\n" +
            "PATCH = small fixes (1.0.0 -> 1.0.1), MINOR = new content (1.1.0), MAJOR = big changes (2.0.0).", MessageType.None);

        string cur = ReleaseBuilder.CurrentVersion;
        EditorGUILayout.LabelField($"Current version: <b>{cur}</b>   (Player Settings > Version)", rich);
        string latest = ReleaseBuilder.LatestBuiltVersion();
        EditorGUILayout.LabelField("Last build: " + (latest ?? "none yet"), rich);
        string iscc = ReleaseBuilder.FindIscc();
        EditorGUILayout.LabelField(iscc != null ? $"Inno Setup: <color=#7CFC6A>found</color> ({iscc})" : "Inno Setup: <color=#FF8A80>not installed</color> - get Inno Setup 6 (free) from jrsoftware.org/isdl.php to make the Setup.exe", rich);
        using (new EditorGUILayout.HorizontalScope())
        {
            ReleaseBuilder.CustomIscc = EditorGUILayout.TextField(new GUIContent("ISCC.exe path (optional)", "Found automatically in most places (registry, PATH, Program Files, X:\\App\\Inno Setup 6...). Otherwise paste ISCC.exe or the Inno Setup folder here."), ReleaseBuilder.CustomIscc);
            if (GUILayout.Button("...", GUILayout.Width(30)))
            {
                string p = EditorUtility.OpenFilePanel("Find ISCC.exe", "C:\\Program Files (x86)", "exe");
                if (!string.IsNullOrEmpty(p)) ReleaseBuilder.CustomIscc = p;
            }
        }
        ReleaseBuilder.Publisher = EditorGUILayout.TextField(new GUIContent("Publisher", "Shown in Windows' installed apps list"), ReleaseBuilder.Publisher);
        makeSetup = EditorGUILayout.Toggle("Make Setup.exe after building", makeSetup);
        EditorGUILayout.Space(6);

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button($"BUILD PATCH\n{ReleaseBuilder.Bumped(cur, ReleaseBuilder.Bump.Patch)}", GUILayout.Height(44))) Run(ReleaseBuilder.Bump.Patch);
                if (GUILayout.Button($"BUILD MINOR\n{ReleaseBuilder.Bumped(cur, ReleaseBuilder.Bump.Minor)}", GUILayout.Height(44))) Run(ReleaseBuilder.Bump.Minor);
                if (GUILayout.Button($"BUILD MAJOR\n{ReleaseBuilder.Bumped(cur, ReleaseBuilder.Bump.Major)}", GUILayout.Height(44))) Run(ReleaseBuilder.Bump.Major);
                if (GUILayout.Button($"REBUILD\n{cur}", GUILayout.Height(44))) Run(ReleaseBuilder.Bump.Same);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(latest == null))
                    if (GUILayout.Button($"MAKE SETUP from the last build ({latest ?? "-"})", GUILayout.Height(26))) message = ReleaseBuilder.MakeSetup(latest);
                if (GUILayout.Button("Open Releases folder", GUILayout.Height(26)))
                {
                    Directory.CreateDirectory(ReleaseBuilder.ReleasesRoot);
                    EditorUtility.RevealInFinder(ReleaseBuilder.ReleasesRoot + Path.DirectorySeparatorChar);
                }
            }
        }
        EditorGUILayout.Space(6);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField(message, rich);
        EditorGUILayout.EndScrollView();
    }

    void Run(ReleaseBuilder.Bump bump)
    {
        string v = ReleaseBuilder.Bumped(ReleaseBuilder.CurrentVersion, bump);
        if (!EditorUtility.DisplayDialog("Release Builder", $"Build AniGame {v} for Windows{(makeSetup ? " and make its Setup.exe" : "")}? This takes a few minutes.", "Build", "Cancel")) return;
        // run outside OnGUI (building inside a GUI event breaks the layout)
        EditorApplication.delayCall += () => { message = ReleaseBuilder.Build(bump, makeSetup); Repaint(); };
    }
}
