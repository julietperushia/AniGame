using UnityEngine;

/// <summary>
/// Terms of Service, Rules, Privacy and Credits (Dec 2026). The texts are Assets/Resources/Legal/*.txt
/// ("# " title, "## " heading, "- " bullet). The player agrees once per PC (PlayerPrefs); raising
/// <see cref="Version"/> shows the Terms again on the next launch. The Release Builder copies the texts next to
/// AniGame.exe and shows the Terms on the installer's licence page.
/// </summary>
public static class Legal
{
    /// <summary>Date of the current Terms. Change it whenever terms / rules / privacy change in a way players must see.</summary>
    public const string Version = "2026-12-11";
    public const string AcceptKey = "AniGame.TermsAccepted";
    /// <summary>Where questions, bug reports and removal requests go.</summary>
    public const string Discord = "thisisjuli174";

    /// <summary>Resource names (Resources/Legal/name.txt) and their tab labels.</summary>
    public static readonly string[] Pages = { "terms", "rules", "privacy", "credits" };
    public static readonly string[] Titles = { "TERMS OF SERVICE", "RULES", "PRIVACY", "CREDITS" };

    public static bool Accepted => PlayerPrefs.GetString(AcceptKey, "") == Version;

    public static void Accept()
    {
        PlayerPrefs.SetString(AcceptKey, Version);
        PlayerPrefs.Save();
    }

    /// <summary>The text of one page, or a short note when the file is missing.</summary>
    public static string Text(string page)
    {
        var t = Resources.Load<TextAsset>("Legal/" + page);
        return t != null ? t.text : $"# {page}\n\nThis page is missing. Contact: Discord {Discord}";
    }
}
