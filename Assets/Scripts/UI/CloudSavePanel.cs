using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings > Save data > CLOUD SAVE (Dec 2026): log in (username + password, Google or Discord) and copy the save to
/// or from the cloud by hand (<see cref="CloudAccount"/>). Without logging in the game keeps working as before: the
/// save stays on this PC. Built at runtime on top of the SAVE DATA panel, so the MainMenu scene needs no rebuild.
/// </summary>
public class CloudSavePanel : MonoBehaviour
{
    static readonly Color Green = new Color(0.25f, 0.65f, 0.4f), Blue = new Color(0.22f, 0.5f, 0.85f);
    static readonly Color GoogleRed = new Color(0.82f, 0.29f, 0.24f), DiscordBlue = new Color(0.35f, 0.4f, 0.93f);

    Text statusText, localText, cloudText, messageText, hintText;
    InputField userInput, passInput, addUserInput, addPassInput;
    GameObject loggedOutGroup, loggedInGroup;
    Button loginButton, createButton, googleButton, discordButton, uploadButton, downloadButton, logoutButton, backButton;
    Button linkGoogleButton, linkDiscordButton, addPasswordButton;
    CloudAccount.Links links;
    bool addingPassword;
    Action onClosed;
    bool busy;
    string confirming;
    float confirmUntil;
    CloudAccount.CloudInfo cloudInfo;
    bool cloudInfoLoaded;
    CancellationTokenSource cancel;

    /// <summary>Opens the panel over <paramref name="canvas"/>. <paramref name="onClosed"/> runs when BACK is pressed.</summary>
    public static CloudSavePanel Open(Transform canvas, Action onClosed)
    {
        var dim = UIFactory.CreateImage(canvas, "CloudSavePanel", new Color(0f, 0f, 0f, 0.86f), null, false, true);
        UIFactory.Stretch(dim.rectTransform);
        var panel = dim.gameObject.AddComponent<CloudSavePanel>();
        panel.onClosed = onClosed;
        panel.Build(dim.transform);
        dim.transform.SetAsLastSibling();
        panel.Refresh();
        panel.Resume();
        return panel;
    }

    void Build(Transform root)
    {
        var panel = UIFactory.CreatePanel(root, "Panel", new Color(0.07f, 0.06f, 0.14f, 1f), true);
        UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240, 760));
        var p = panel.transform;
        var title = UIFactory.CreateText(p, "Title", "CLOUD SAVE", 46, UIFactory.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        UIFactory.TopStrip(title.rectTransform, 24, 64, 44, 44);
        UIFactory.AddShadow(title, UIFactory.ShadowColor, 3f);
        statusText = UIFactory.CreateText(p, "Status", "", 22, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopStrip(statusText.rectTransform, 96, 64, 44, 44);
        UIFactory.BestFit(statusText, 13);

        // ---- logged out: username + password, Google, Discord
        loggedOutGroup = UIFactory.CreateRect("LoggedOut", p).gameObject;
        UIFactory.Stretch((RectTransform)loggedOutGroup.transform);
        var lo = loggedOutGroup.transform;
        var userLabel = UIFactory.CreateText(lo, "UserLabel", "Username", 20, UIFactory.TextDim, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(userLabel.rectTransform, 44, 172, 560, 32);
        userInput = UIFactory.CreateInputField(lo, "Username", "3-20 letters, numbers or . - @ _", 24);
        UIFactory.TopLeft((RectTransform)userInput.transform, 44, 206, 560, 64);
        userInput.characterLimit = 20;
        var passLabel = UIFactory.CreateText(lo, "PassLabel", "Password", 20, UIFactory.TextDim, TextAnchor.MiddleLeft);
        UIFactory.TopLeft(passLabel.rectTransform, 636, 172, 560, 32);
        passInput = UIFactory.CreateInputField(lo, "Password", "8-30 characters", 24);
        UIFactory.TopLeft((RectTransform)passInput.transform, 636, 206, 560, 64);
        passInput.contentType = InputField.ContentType.Password;
        passInput.characterLimit = 30;
        var rules = UIFactory.CreateText(lo, "Rules", "Password: 8-30 characters with an upper-case letter, a lower-case letter, a number and a symbol.", 17, UIFactory.TextDim, TextAnchor.MiddleLeft);
        UIFactory.TopStrip(rules.rectTransform, 276, 28, 44, 44);
        loginButton = UIFactory.CreateButton(lo, "LogIn", "LOG IN", Green, 28);
        UIFactory.TopLeft((RectTransform)loginButton.transform, 44, 316, 560, 80);
        createButton = UIFactory.CreateButton(lo, "Create", "CREATE ACCOUNT", Blue, 28);
        UIFactory.TopLeft((RectTransform)createButton.transform, 636, 316, 560, 80);
        var or = UIFactory.CreateText(lo, "Or", "or", 20, UIFactory.TextDim, TextAnchor.MiddleCenter);
        UIFactory.TopStrip(or.rectTransform, 404, 30, 44, 44);
        googleButton = UIFactory.CreateButton(lo, "Google", "LOG IN WITH GOOGLE", GoogleRed, 26);
        UIFactory.TopLeft((RectTransform)googleButton.transform, 44, 440, 560, 80);
        discordButton = UIFactory.CreateButton(lo, "Discord", "LOG IN WITH DISCORD", DiscordBlue, 26);
        UIFactory.TopLeft((RectTransform)discordButton.transform, 636, 440, 560, 80);

        // ---- logged in: save to / load from the cloud
        loggedInGroup = UIFactory.CreateRect("LoggedIn", p).gameObject;
        UIFactory.Stretch((RectTransform)loggedInGroup.transform);
        var li = loggedInGroup.transform;
        localText = UIFactory.CreateText(li, "Local", "", 22, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopStrip(localText.rectTransform, 176, 60, 44, 44);
        UIFactory.BestFit(localText, 13);
        cloudText = UIFactory.CreateText(li, "Cloud", "", 22, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopStrip(cloudText.rectTransform, 240, 60, 44, 44);
        UIFactory.BestFit(cloudText, 13);
        uploadButton = UIFactory.CreateButton(li, "Upload", "SAVE TO CLOUD", Green, 28);
        UIFactory.TopLeft((RectTransform)uploadButton.transform, 44, 316, 560, 90);
        downloadButton = UIFactory.CreateButton(li, "Download", "LOAD FROM CLOUD", Blue, 28);
        UIFactory.TopLeft((RectTransform)downloadButton.transform, 636, 316, 560, 90);
        var hint = hintText = UIFactory.CreateText(li, "Hint",
            "Nothing is uploaded by itself: press SAVE TO CLOUD whenever you want an online copy. LOAD FROM CLOUD replaces this PC's save " +
            "(a backup is kept first). EXPORT / IMPORT on the previous screen still work with files on this PC.", 18, UIFactory.TextDim, TextAnchor.UpperLeft);
        UIFactory.TopStrip(hint.rectTransform, 420, 60, 44, 44);
        UIFactory.BestFit(hint, 12);
        logoutButton = UIFactory.CreateButton(li, "LogOut", "LOG OUT", UIFactory.PanelLight, 22);
        UIFactory.TopLeft((RectTransform)logoutButton.transform, 44, 496, 250, 64);
        // more ways to log in to this same account (any of them opens the same cloud save)
        linkGoogleButton = UIFactory.CreateButton(li, "LinkGoogle", "LINK GOOGLE", GoogleRed, 20);
        UIFactory.TopLeft((RectTransform)linkGoogleButton.transform, 310, 496, 280, 64);
        linkDiscordButton = UIFactory.CreateButton(li, "LinkDiscord", "LINK DISCORD", DiscordBlue, 20);
        UIFactory.TopLeft((RectTransform)linkDiscordButton.transform, 606, 496, 280, 64);
        addPasswordButton = UIFactory.CreateButton(li, "AddPassword", "ADD USERNAME", Blue, 20);
        UIFactory.TopLeft((RectTransform)addPasswordButton.transform, 902, 496, 294, 64);
        addUserInput = UIFactory.CreateInputField(li, "AddUsername", "New username (3-20: letters, numbers . - @ _)", 22);
        UIFactory.TopLeft((RectTransform)addUserInput.transform, 44, 420, 560, 64);
        addUserInput.characterLimit = 20;
        addPassInput = UIFactory.CreateInputField(li, "AddPassword", "Password (8-30, upper + lower + number + symbol)", 22);
        UIFactory.TopLeft((RectTransform)addPassInput.transform, 636, 420, 560, 64);
        addPassInput.contentType = InputField.ContentType.Password;
        addPassInput.characterLimit = 30;
        addUserInput.gameObject.SetActive(false);
        addPassInput.gameObject.SetActive(false);

        messageText = UIFactory.CreateText(p, "Message", "", 21, UIFactory.TextMain, TextAnchor.UpperLeft);
        UIFactory.TopStrip(messageText.rectTransform, 574, 76, 44, 44);
        UIFactory.BestFit(messageText, 12);
        backButton = UIFactory.CreateButton(p, "Back", "BACK", UIFactory.Accent, 24);
        UIFactory.Place((RectTransform)backButton.transform, new Vector2(1f, 0f), new Vector2(-44, 34), new Vector2(240, 70));

        loginButton.onClick.AddListener(() => PasswordLogin(false));
        createButton.onClick.AddListener(() => PasswordLogin(true));
        googleButton.onClick.AddListener(() => BrowserLogin("google"));
        discordButton.onClick.AddListener(() => BrowserLogin("discord"));
        uploadButton.onClick.AddListener(Upload);
        downloadButton.onClick.AddListener(Download);
        logoutButton.onClick.AddListener(LogOut);
        linkGoogleButton.onClick.AddListener(() => BrowserLogin("google", true));
        linkDiscordButton.onClick.AddListener(() => BrowserLogin("discord", true));
        addPasswordButton.onClick.AddListener(AddPassword);
        backButton.onClick.AddListener(Close);
    }

    void Update()
    {
        if (confirming != null && Time.unscaledTime > confirmUntil) CancelConfirm();
    }

    void OnDestroy()
    {
        cancel?.Cancel();
    }

    void Close()
    {
        cancel?.Cancel();
        onClosed?.Invoke();
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------- state

    void Refresh()
    {
        bool signedIn = CloudAccount.SignedIn;
        loggedOutGroup.SetActive(!signedIn);
        loggedInGroup.SetActive(signedIn);
        if (signedIn)
        {
            string ways = links?.Text() ?? "";
            statusText.text = $"Logged in with {CloudAccount.MethodName(CloudAccount.Method)} as <b>{CloudAccount.DisplayName}</b>.\n" +
                              (ways.Length > 0 ? $"<color=#9AA4B5>Ways to log in to this account: {ways}. Link more below: any of them opens the same cloud save.</color>"
                                               : "<color=#9AA4B5>Link more ways to log in below: any of them opens the same cloud save.</color>");
            var d = PlayerProfile.Data;
            localText.text = $"<color=#9AA4B5>This PC:</color>  <b>{PlayerProfile.CharacterName}</b>  |  {d.cards.Count} cards  |  LOC {PlayerProfile.HighestUnlockedLocation}  |  {d.gold:N0} gold, {d.diamonds:N0} diamonds";
            cloudText.text = "<color=#9AA4B5>Cloud:</color>  " + (cloudInfoLoaded ? CloudAccount.Describe(cloudInfo) : "checking...");
        }
        else
        {
            statusText.text = "Not logged in. You can keep playing without an account: your save stays on this PC.\n" +
                              "<color=#9AA4B5>Log in only if you want to keep a copy of your save online and load it on another PC.</color>";
        }
        foreach (var b in new[] { loginButton, createButton, googleButton, discordButton, uploadButton, downloadButton, logoutButton, linkGoogleButton, linkDiscordButton, addPasswordButton })
            b.interactable = !busy;
        linkGoogleButton.gameObject.SetActive(links != null && !links.google);
        linkDiscordButton.gameObject.SetActive(links != null && !links.discord);
        addPasswordButton.gameObject.SetActive(links != null && string.IsNullOrEmpty(links.username));
        bool adding = addingPassword && addPasswordButton.gameObject.activeSelf;
        addUserInput.gameObject.SetActive(adding);
        addPassInput.gameObject.SetActive(adding);
        hintText.gameObject.SetActive(!adding);
        UIFactory.ButtonLabel(addPasswordButton).text = adding ? "SAVE USERNAME" : "ADD USERNAME";
        downloadButton.interactable = !busy && cloudInfo != null;
    }

    void Say(string text) { if (messageText != null) messageText.text = text ?? ""; }
    void Fail(Exception ex) => Say($"<color=#FF6B6B>{CloudAccount.Explain(ex)}</color>");

    async void Resume()
    {
        if (!CloudAccount.Remembered && !CloudAccount.SignedIn) return;
        busy = true; Refresh();
        Say("Logging you back in...");
        try
        {
            bool ok = await CloudAccount.ResumeAsync();
            if (this == null) return;
            Say(ok ? "" : "Your last login ended. Log in again.");
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
        if (CloudAccount.SignedIn) LoadCloudInfo();
    }

    async void LoadCloudInfo()
    {
        cloudInfoLoaded = false;
        Refresh();
        LoadLinks();
        try
        {
            cloudInfo = await CloudAccount.GetInfoAsync();
            if (this == null) return;
            cloudInfoLoaded = true;
        }
        catch (Exception ex)
        {
            if (this == null) return;
            cloudInfo = null;
            cloudInfoLoaded = true;
            Fail(ex);
        }
        Refresh();
    }

    async void LoadLinks()
    {
        try
        {
            var l = await CloudAccount.GetLinksAsync();
            if (this == null) return;
            links = l;
        }
        catch (Exception)
        {
            if (this == null) return;
            links = new CloudAccount.Links { google = CloudAccount.Method == "google", discord = CloudAccount.Method == "discord", username = CloudAccount.Method == "password" ? CloudAccount.DisplayName : "" };
        }
        Refresh();
    }

    // ---------------------------------------------------------------- login

    async void PasswordLogin(bool create)
    {
        if (busy) return;
        string user = (userInput.text ?? "").Trim(), pass = passInput.text ?? "";
        if (user.Length < 3 || pass.Length < 8) { Say("<color=#FF6B6B>Enter a username (3-20 characters) and a password (8-30 characters).</color>"); return; }
        busy = true; Refresh();
        Say(create ? "Creating your account..." : "Logging in...");
        try
        {
            await CloudAccount.SignInWithPasswordAsync(user, pass, create);
            if (this == null) return;
            passInput.text = "";
            Say(create ? "<color=#7CFC6A>Account created. You're logged in.</color>" : "<color=#7CFC6A>Logged in.</color>");
            SfxSynth.Play("buff", 0.6f);
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
        if (CloudAccount.SignedIn) LoadCloudInfo();
    }

    async void BrowserLogin(string provider, bool link = false)
    {
        if (busy) return;
        busy = true; Refresh();
        cancel?.Cancel();
        cancel = new CancellationTokenSource();
        try
        {
            await CloudAccount.SignInWithBrowserAsync(provider, Say, cancel.Token, link);
            if (this == null) return;
            Say(link ? $"<color=#7CFC6A>{CloudAccount.MethodName(provider)} is linked: it now opens this account too.</color>" : "<color=#7CFC6A>Logged in.</color>");
            SfxSynth.Play("buff", 0.6f);
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
        if (CloudAccount.SignedIn) LoadCloudInfo();
    }

    async void AddPassword()
    {
        if (busy) return;
        if (!addingPassword) { addingPassword = true; Refresh(); Say("Pick a username and password for this account, then press SAVE USERNAME."); return; }
        string user = (addUserInput.text ?? "").Trim(), pass = addPassInput.text ?? "";
        if (user.Length < 3 || pass.Length < 8) { Say("<color=#FF6B6B>Enter a username (3-20 characters) and a password (8-30 characters).</color>"); return; }
        busy = true; Refresh();
        Say("Adding the username...");
        try
        {
            await CloudAccount.AddPasswordAsync(user, pass);
            if (this == null) return;
            addingPassword = false;
            addPassInput.text = "";
            Say($"<color=#7CFC6A>Username {user} added: you can log in with it too.</color>");
            SfxSynth.Play("buff", 0.6f);
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
        if (CloudAccount.SignedIn) LoadLinks();
    }

    void LogOut()
    {
        if (busy) return;
        CloudAccount.SignOut();
        links = null;
        addingPassword = false;
        cloudInfo = null;
        cloudInfoLoaded = false;
        CancelConfirm();
        Say("Logged out. Your save on this PC is unchanged.");
        Refresh();
    }

    // ---------------------------------------------------------------- save to / load from the cloud

    bool Confirm(string what, Button button, string label, string question)
    {
        if (confirming == what && Time.unscaledTime <= confirmUntil) { CancelConfirm(); return true; }
        CancelConfirm();
        confirming = what;
        confirmUntil = Time.unscaledTime + 10f;
        UIFactory.ButtonLabel(button).text = label;
        button.image.color = UIFactory.Accent2;
        Say(question);
        return false;
    }

    void CancelConfirm()
    {
        confirming = null;
        if (uploadButton != null) { UIFactory.ButtonLabel(uploadButton).text = "SAVE TO CLOUD"; uploadButton.image.color = Green; }
        if (downloadButton != null) { UIFactory.ButtonLabel(downloadButton).text = "LOAD FROM CLOUD"; downloadButton.image.color = Blue; }
    }

    async void Upload()
    {
        if (busy) return;
        if (cloudInfo != null && !Confirm("upload", uploadButton, "CONFIRM: REPLACE CLOUD SAVE",
                "The cloud already has: " + CloudAccount.Describe(cloudInfo) +
                "\n<color=#FFD54F>Click CONFIRM within 10 seconds to replace it with this PC's save.</color>"))
            return;
        busy = true; Refresh();
        Say("Saving to the cloud...");
        try
        {
            cloudInfo = await CloudAccount.UploadAsync();
            if (this == null) return;
            cloudInfoLoaded = true;
            Say("<color=#7CFC6A>Saved to the cloud.</color>");
            SfxSynth.Play("buff", 0.8f);
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
    }

    async void Download()
    {
        if (busy) return;
        if (cloudInfo == null) { Say("No cloud save yet. Press SAVE TO CLOUD first (on the PC that has your progress)."); return; }
        if (!Confirm("download", downloadButton, "CONFIRM: REPLACE THIS PC'S SAVE",
                "Load: " + CloudAccount.Describe(cloudInfo) +
                "\n<color=#FFD54F>This replaces the progress on this PC (a backup is kept). Click CONFIRM within 10 seconds.</color>"))
            return;
        busy = true; Refresh();
        Say("Loading from the cloud...");
        try
        {
            string text = await CloudAccount.DownloadAsync();
            if (this == null) return;
            string err = SaveTransfer.ImportText(text, out string warning);
            if (err != null) throw new Exception(err + ".");
            if (warning != null) Debug.LogWarning("[AniGame] " + warning);
            SfxSynth.Play("win", 0.8f);
            GameSession.LoadScene(SceneNames.MainMenu); // reload everything with the loaded save
            return;
        }
        catch (Exception ex) { if (this == null) return; Fail(ex); }
        busy = false;
        Refresh();
    }
}
