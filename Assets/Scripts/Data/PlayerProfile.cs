using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public enum OrbType { Fusion, Element, Talent, God, Clone }

/// <summary>Talent Orb rerolls (Dec 2026): First = the card's talent (God: its active), Second = a God card's passive.</summary>
public enum TalentRerollMode { Random, KeepFirst, KeepSecond, SeriesFirst, SeriesSecond, SpeciesFirst, SpeciesSecond }

/// <summary>One talent reroll a card can use: its mode, the dropdown text and its price in Talent Orbs.</summary>
public struct TalentRerollOption
{
    public TalentRerollMode mode;
    public string label;
    public int orbs;
    public TalentRerollOption(TalentRerollMode mode, string label, int orbs) { this.mode = mode; this.label = label; this.orbs = orbs; }
}

/// <summary>Everything saved to disk (JSON in Application.persistentDataPath).</summary>
[Serializable]
public class SaveData
{
    public int version = PlayerProfile.SaveVersion;
    /// <summary>Game version (Application.version) that last opened this save.</summary>
    public string lastGameVersion = "";
    /// <summary>CardDatabase.dataVersion this save was made with (campaign sheet hash).</summary>
    public string dataVersion;

    // The player's own character: the only character they can collect (user rule, 15 Nov 2026)
    public bool hasCharacter;
    public string characterName = "";
    /// <summary>"" = none yet, "file" = imported picture (persistentDataPath/character_portrait.png), "gallery:KEY" = a built-in portrait.</summary>
    public string characterSource = "";

    public int gold = GameRules.StartGold;
    public int diamonds;
    public int fusionOrbs = GameRules.StartFusionOrbs;
    public int elementOrbs;
    public int talentOrbs;
    public int godOrbs;
    /// <summary>Clone Orbs (shop, 50,000 gold): copy a card into a frozen clone.</summary>
    public int cloneOrbs;
    /// <summary>Set once the save was moved to unique cards (one card = one build, in one slot).</summary>
    public bool uniqueCardsMigrated;

    public int stamina = GameRules.BaseMaxStamina;
    public long staminaTimestamp;

    public int nextUid = 1;
    public List<CardInstance> cards = new List<CardInstance>();
    public List<BuildSlot> slots = new List<BuildSlot>();
    public int activeSlot;
    public List<string> buffs = new List<string>();

    /// <summary>Cleared floor count per LOC (index 0 = LOC 1). Floors are cleared in order.</summary>
    public List<int> clearedFloors = new List<int>();

    /// <summary>Hidden Location (3v3): floors cleared, in order (LOC 1 floor 1 = 1 ... LOC 20 floor 3 = 60).</summary>
    public int hiddenCleared;
    public int hiddenWins;

    /// <summary>Boss location: gates cleared, in order.</summary>
    public int bossCleared;
    public int bossWins;

    /// <summary>Minigames: unix time when the next game can start (shared cooldown).</summary>
    public long minigameReadyAt;
    public int minigamesPlayed;

    /// <summary>Tutorials: tours finished (their one-time reward was given) and tours already offered on a first visit.</summary>
    public List<string> tutorialsDone = new List<string>();

    /// <summary>Resource farm: upgrade currency, level, when it was last collected, unpaid fractions (fragments, gold, cards, orbs, diamonds).</summary>
    public int fragments;
    public int farmLevel = 1;
    public long farmLastCollect;
    public float[] farmCarry = new float[5];
    public int farmCollects;

    /// <summary>Open world: the seed the whole map is made from (0 = not made yet) and the NPCs beaten (they are gone for good).</summary>
    public int worldSeed;
    public List<string> npcDefeated = new List<string>();
    /// <summary>Where the hero last stood in the town / world (tiles): the game reopens there.</summary>
    public bool hasTownPos;
    public float townX, townY;
    public List<string> tutorialsOffered = new List<string>();

    public int battlesWon;
    public int battlesLost;
    public int packsOpened;
    public int fusionsSucceeded;
    public int fusionsFailed;
    public int goldSpent;
    public int cashbackEarned;

    public int battleSpeed = 1;
    public float sfxVolume = 0.7f;
    public float musicVolume = 0.7f;

    /// <summary>Card materials per rarity tier (Common .. God). Used as fusion fodder.</summary>
    public int[] materials = new int[9];
    /// <summary>Exchange new cards (packs and drops) up to this rarity for materials automatically.</summary>
    public bool autoExchange;
    public int autoExchangeMaxTier = 1;

    /// <summary>HMAC of everything above: a save edited outside the game is detected and rejected.</summary>
    public string integrity = "";
}

public class BattleRewards
{
    public bool victory;
    public bool firstClear;
    public bool locationCleared;
    public int gold;
    public int stamina;
    public int fusionOrbs;
    public int elementOrbs;
    public int talentOrbs;
    public int diamonds;
    public int godOrbs;
    public int fragments;
    public CardInstance droppedCard;
    public bool rareEncounter;
    /// <summary>Text lines (kept for logs); the result screen shows the numbers above as pictures.</summary>
    public readonly List<string> lines = new List<string>();
    /// <summary>Short notes shown under the reward pictures (LOC cleared, buffs that triggered...).</summary>
    public readonly List<string> notes = new List<string>();
}

public class FusionResult
{
    public bool success;
    public bool blessed;      // Fusion Blessing jumped one extra rarity
    public float rate;
    public CardRarity from;
    public CardRarity to;
    public int orbsSpent;
    public int fodderLost;
    public int fodderSaved;   // Fusion Protection kept 1 fodder on a fail
    public bool orbRefund;    // Lucky Fusion gave 1 orb back
}

/// <summary>Result of an auto merge run.</summary>
public class AutoMergeResult
{
    public int attempts, successes, fails, blessed;
    public int orbsSpent, orbsRefunded, fodderUsed, fodderSaved;
    public string stopReason = "";
    /// <summary>Main cards that ranked up: uid -> (starting rarity, final rarity).</summary>
    public readonly Dictionary<int, (CardRarity from, CardRarity to)> upgraded = new Dictionary<int, (CardRarity, CardRarity)>();
}

/// <summary>
/// Save data + every rule that changes it: the player's character, build slots, rerolls, fusion, gacha, shop,
/// permanent buffs, stamina, dismantling and floor rewards (design doc + user changes of 15 Nov 2026).
/// </summary>
public static partial class PlayerProfile
{
    public const int SaveVersion = 2;
    public const int StaminaCost = GameRules.StaminaCost;
    public const int StaminaRegenSeconds = GameRules.StaminaRegenSeconds;
    public const string PlayerCardKey = "player";

    static SaveData data;

    /// <summary>Raised after every Save() so UI can refresh.</summary>
    public static event Action Changed;

    public static string SavePath => Path.Combine(Application.persistentDataPath, "anigame_save.json");
    public static string PortraitPath => Path.Combine(Application.persistentDataPath, "character_portrait.png");
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static SaveData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    // ================================================================== save / load

    /// <summary>Set when the last Load had to reject or repair the save (shown once on the main menu).</summary>
    public static string LoadWarning;

    public static void Load()
    {
        data = null;
        if (File.Exists(SavePath))
        {
            var loaded = ReadVerified(SavePath, out bool tampered);
            if (tampered)
            {
                BackupSave("tampered");
                bool backupTampered = true;
                SaveData backup = File.Exists(BackupPath) ? ReadVerified(BackupPath, out backupTampered) : null;
                if (backup != null && !backupTampered)
                {
                    loaded = backup;
                    LoadWarning = "Your save file was changed outside the game, so the last valid save was restored.";
                }
                else
                {
                    loaded = null;
                    LoadWarning = "Your save file was changed outside the game and could not be trusted, so a new game was started (the file was kept as a backup).";
                }
                Debug.LogWarning("[AniGame] " + LoadWarning);
            }
            data = loaded;
        }

        // A save from another game version or campaign sheet is KEPT (players update the game with each new
        // Setup.exe): a backup is made, then Validate() repairs what changed (missing lists, removed cards, slots).
        string current = CurrentDataVersion;
        if (data != null && (data.version != SaveVersion || (!string.IsNullOrEmpty(current) && data.dataVersion != current)))
        {
            BackupSave(data.version != SaveVersion ? $"v{data.version}" : "campaign_" + (string.IsNullOrEmpty(data.dataVersion) ? "legacy" : data.dataVersion.Substring(0, Mathf.Min(8, data.dataVersion.Length))));
            if (data.version > SaveVersion)
            {
                LoadWarning = "This save was made by a newer version of AniGame. It still works, but please install the newest version (a backup of the save was kept).";
                Debug.LogWarning("[AniGame] " + LoadWarning);
            }
            else
            {
                Debug.Log($"[AniGame] Save from an older game version / campaign sheet: kept and updated (backup made). v{data.version} -> v{SaveVersion}");
                data.version = SaveVersion;
            }
            if (!string.IsNullOrEmpty(current)) data.dataVersion = current;
            data.lastGameVersion = Application.version;
        }
        else if (data != null && data.lastGameVersion != Application.version) data.lastGameVersion = Application.version;

        if (data == null) NewGame();
        else Validate();
        UpdateStamina();
        ResetCharacterCache();
    }

    public static void Save()
    {
        if (data == null) return;
#if UNITY_EDITOR
        if (dryRun) return; // dev tests on a fake save (PlayerProfile.DevTests.cs)
#endif
        try
        {
            string json = Sign(data);
            File.WriteAllText(SavePath, json);
            File.WriteAllText(BackupPath, json);
            PlayerPrefs.SetString(SignedPrefKey, data.integrity);
            PlayerPrefs.Save();
        }
        catch (Exception ex) { Debug.LogError($"[AniGame] Failed to save: {ex.Message}"); }
        Changed?.Invoke();
    }

    // ================================================================== save integrity (anti-cheat)

    public static string BackupPath => SavePath + ".bak";
    const string SignedPrefKey = "AniGame.SignedSave";
    const string IntegrityKey = "AniGame|save-integrity|9d41c7e2b6a0|Juli-and-friends|v1";

    /// <summary>HMAC-SHA256 (hex) of a text with the game's secret key.</summary>
    public static string Hash(string text)
    {
        using (var h = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(IntegrityKey)))
        {
            var bytes = h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text ?? ""));
            var sb = new System.Text.StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    /// <summary>Fills save.integrity and returns the signed JSON.</summary>
    public static string Sign(SaveData save)
    {
        save.integrity = "";
        save.integrity = Hash(JsonUtility.ToJson(save, true));
        return JsonUtility.ToJson(save, true);
    }

    /// <summary>
    /// Checks a signed JSON text exactly as it was written: the hash was taken over the same text with the hash
    /// field empty. Unlike re-serializing the loaded object, this still works after new fields are added to the
    /// save format in an update (old saves keep verifying).
    /// </summary>
    public static bool IsValidText(string json, string field, string stored)
    {
        if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(stored)) return false;
        string signedPart = $"\"{field}\": \"{stored}\"";
        if (!json.Contains(signedPart)) return false;
        return Hash(json.Replace(signedPart, $"\"{field}\": \"\"")) == stored;
    }

    public static bool IsValid(SaveData save)
    {
        if (save == null || string.IsNullOrEmpty(save.integrity)) return false;
        string stored = save.integrity;
        save.integrity = "";
        bool ok = Hash(JsonUtility.ToJson(save, true)) == stored;
        save.integrity = stored;
        return ok;
    }

    /// <summary>Reads a save file. tampered = the hash does not match (or an unsigned file where a signed save existed).</summary>
    static SaveData ReadVerified(string path, out bool tampered)
    {
        tampered = false;
        SaveData save;
        string text = null;
        try { text = File.ReadAllText(path); save = JsonUtility.FromJson<SaveData>(text); }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AniGame] Could not read {Path.GetFileName(path)}: {ex.Message}");
            tampered = true;
            return null;
        }
        if (save == null) { tampered = true; return null; }
        if (string.IsNullOrEmpty(save.integrity))
        {
            // Saves made before protection existed are accepted once (then signed); after that an unsigned file means editing.
            tampered = PlayerPrefs.HasKey(SignedPrefKey);
            return tampered ? null : save;
        }
        tampered = !(IsValidText(text, "integrity", save.integrity) || IsValid(save));
        return tampered ? null : save;
    }

    /// <summary>Replaces the whole save (used by import) and signs it.</summary>
    public static void ApplyImportedSave(SaveData save)
    {
        data = save;
        Validate();
        UpdateStamina();
        ResetCharacterCache();
        Save();
    }

    public static void DeleteSave()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
        if (File.Exists(BackupPath)) File.Delete(BackupPath);
        data = null;
        ResetCharacterCache();
    }

    static string CurrentDataVersion
    {
        get
        {
            var db = CardDatabase.Instance;
            return db != null ? db.dataVersion : null;
        }
    }

    /// <summary>Copies the save file to a timestamped backup (used before importing another save).</summary>
    public static void BackupCurrentSave(string tag) => BackupSave(tag);

    static void BackupSave(string tag)
    {
        try
        {
            if (!File.Exists(SavePath)) return;
            string safe = string.IsNullOrEmpty(tag) ? "old" : tag.Replace('/', '_').Replace('\\', '_');
            File.Copy(SavePath, Path.Combine(Application.persistentDataPath, $"anigame_save_backup_{safe}_{DateTime.Now:yyyyMMdd_HHmmss}.json"), true);
        }
        catch (Exception ex) { Debug.LogWarning($"[AniGame] Could not back up the old save: {ex.Message}"); }
    }

    static void NewGame()
    {
        data = new SaveData { staminaTimestamp = Now, dataVersion = CurrentDataVersion };
        EnsureSlots();
        GiveStarterCard();
        Save();
    }

    /// <summary>Starter: one Common card of the player's character with a random build, placed in slot 1.</summary>
    static void GiveStarterCard()
    {
        var card = AddCard(CardRarity.Common, RandomBuild(CardRarity.Common));
        data.slots[0].cardUid = card.uid;
        data.slots[0].build = card.build;
        data.activeSlot = 0;
    }

    static void EnsureSlots()
    {
        if (data.slots == null) data.slots = new List<BuildSlot>();
        while (data.slots.Count < GameRules.SlotCount) data.slots.Add(new BuildSlot());
        data.slots[0].unlocked = true; // slot 1 is free
    }

    static void Validate()
    {
        if (data.cards == null) data.cards = new List<CardInstance>();
        if (data.clearedFloors == null) data.clearedFloors = new List<int>();
        if (data.buffs == null) data.buffs = new List<string>();
        if (data.tutorialsDone == null) data.tutorialsDone = new List<string>();
        if (data.tutorialsOffered == null) data.tutorialsOffered = new List<string>();
        if (data.npcDefeated == null) data.npcDefeated = new List<string>();
        if (data.farmLevel < 1) data.farmLevel = 1;
        if (data.farmCarry == null || data.farmCarry.Length < 5) data.farmCarry = new float[5];
        if (data.farmLastCollect <= 0 || data.farmLastCollect > Now) data.farmLastCollect = Now; // the farm starts filling now
        if (data.fragments < 0) data.fragments = 0;
        if (data.characterName == null) data.characterName = "";
        if (data.characterSource == null) data.characterSource = "";
        EnsureSlots();
        foreach (var c in data.cards)
        {
            if (c.build == null) c.build = RandomBuild(c.rarity);
            if (c.uid >= data.nextUid) data.nextUid = c.uid + 1;
            c.key = PlayerCardKey; // every card is the player's character
        }
        foreach (var s in data.slots)
            if (s.HasCard && FindCard(s.cardUid) == null) s.cardUid = 0;
        if (!data.uniqueCardsMigrated)
        {
            MigrateUniqueCards();
            data.uniqueCardsMigrated = true;
        }
        if (data.cards.Count == 0) GiveStarterCard();
        if (!data.slots.Any(s => s.HasCard) && data.cards.Count > 0)
        {
            var first = data.cards.FirstOrDefault(c => !c.clone) ?? data.cards[0];
            data.slots[0].cardUid = first.uid;
            data.slots[0].build = first.build;
        }
        SyncSlots();
        data.activeSlot = ValidActiveSlot(data.activeSlot);
        if (data.stamina > MaxStamina) data.stamina = MaxStamina;
        if (data.materials == null || data.materials.Length != GameRules.MaxTier + 1)
        {
            var m = new int[GameRules.MaxTier + 1];
            if (data.materials != null) System.Array.Copy(data.materials, m, Mathf.Min(m.Length, data.materials.Length));
            data.materials = m;
        }
        data.autoExchangeMaxTier = Mathf.Clamp(data.autoExchangeMaxTier, 0, GameRules.MaxTier);
        // God cards carry two talents (one active, one passive)
        foreach (var c in data.cards)
            if (c.Tier >= GameRules.MaxTier) EnsureGodTalents(c.build);
        foreach (var s in data.slots)
        {
            var c = s.HasCard ? FindCard(s.cardUid) : null;
            if (c != null && c.Tier >= GameRules.MaxTier && s.build != null) EnsureGodTalents(s.build);
        }
    }

    /// <summary>Old saves kept a separate build per slot, so one card could sit in several slots with different
    /// rolls. Now a card has one build and lives in one slot: the first slot's build becomes the card's build, and
    /// every other slot holding the same card gets a free, frozen clone with that slot's build.</summary>
    static void MigrateUniqueCards()
    {
        var seen = new HashSet<int>();
        int clones = 0;
        foreach (var s in data.slots)
        {
            if (!s.HasCard) continue;
            var card = FindCard(s.cardUid);
            if (card == null) continue;
            var b = s.build ?? card.build;
            if (seen.Add(card.uid)) { card.build = b; continue; }
            var copy = new CardInstance
            {
                uid = data.nextUid++, key = PlayerCardKey, rarity = card.rarity, build = b.Clone(),
                godBonus = card.godBonus, clone = true,
            };
            data.cards.Add(copy);
            s.cardUid = copy.uid;
            clones++;
        }
        if (clones > 0)
        {
            string msg = $"Cards are now unique: one card, one build, one slot. {clones} slot{(clones == 1 ? "" : "s")} that shared a card got a free CLONE with the same build (clones can battle and be sold, but not changed).";
            LoadWarning = string.IsNullOrEmpty(LoadWarning) ? msg : LoadWarning + "\n\n" + msg;
            Debug.Log("[AniGame] " + msg);
        }
    }

    // ================================================================== the player's character

    static Card characterCard;
    static Sprite characterSprite;
    static Texture2D characterTexture;

    public static bool HasCharacter => Data.hasCharacter && !string.IsNullOrEmpty(Data.characterName);

    /// <summary>Set by the character screen while editing so card previews show the unsaved name / picture.</summary>
    public static string PreviewName;
    public static Sprite PreviewSprite;
    public static string CharacterName => string.IsNullOrEmpty(Data.characterName) ? "Hero" : Data.characterName;

    /// <summary>The player's character as a runtime Card (name + portrait). Every player card uses it as its art.</summary>
    public static Card CharacterCard
    {
        get
        {
            if (characterCard == null)
            {
                characterCard = ScriptableObject.CreateInstance<Card>();
                characterCard.hideFlags = HideFlags.HideAndDontSave;
                characterCard.name = PlayerCardKey;
            }
            characterCard.cardName = PreviewName ?? CharacterName;
            characterCard.cardImg = PreviewSprite != null ? PreviewSprite : CharacterSprite;
            characterCard.anime = "";
            return characterCard;
        }
    }

    public static Sprite CharacterSprite
    {
        get
        {
            if (characterSprite != null) return characterSprite;
            string src = Data.characterSource ?? "";
            if (src.StartsWith("gallery:"))
            {
                var db = CardDatabase.Instance;
                var card = db != null ? db.FindByKey(src.Substring(8)) : null;
                characterSprite = card != null ? card.cardImg : null;
            }
            else if (src == "file" && File.Exists(PortraitPath))
            {
                try
                {
                    characterTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (characterTexture.LoadImage(File.ReadAllBytes(PortraitPath)))
                    {
                        characterTexture.wrapMode = TextureWrapMode.Clamp;
                        characterSprite = Sprite.Create(characterTexture, new Rect(0, 0, characterTexture.width, characterTexture.height), new Vector2(0.5f, 0.5f), 100f);
                        characterSprite.name = "CharacterPortrait";
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[AniGame] Could not load the character picture: " + ex.Message); }
            }
            return characterSprite;
        }
    }

    public static void ResetCharacterCache()
    {
        characterSprite = null;
        if (characterTexture != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(characterTexture); else UnityEngine.Object.DestroyImmediate(characterTexture); }
        characterTexture = null;
    }

    /// <summary>Sets the character name and picture source ("file" or "gallery:KEY"). Returns an error or null.</summary>
    public static string SetCharacter(string name, string source)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return "Type a name for your character";
        if (name.Length > 20) return "Names can be at most 20 characters";
        if (string.IsNullOrEmpty(source)) return "Choose a picture for your character";
        Data.characterName = name;
        Data.characterSource = source;
        Data.hasCharacter = true;
        ResetCharacterCache();
        Save();
        return null;
    }

    // ================================================================== permanent buffs

    public static bool Has(string buffId) => Data.buffs != null && Data.buffs.Contains(buffId);
    public static bool GodUnlocked => Has(Buffs.NewGeneration);

    public static string CanBuyBuff(BuffDefinition b)
    {
        if (b == null) return "Unknown buff";
        if (Has(b.id)) return "Already owned";
        if (b.currency == BuffCurrency.Gold && Data.gold < b.price) return $"Needs {b.price:N0} gold";
        if (b.currency == BuffCurrency.Diamonds && Data.diamonds < b.price) return $"Needs {b.price:N0} diamonds";
        if (b.fragments > 0 && Data.fragments < b.fragments) return $"Needs {b.fragments:N0} fragments (you have {Data.fragments:N0})";
        return null;
    }

    public static string BuyBuff(string id)
    {
        var b = Buffs.Find(id);
        string err = CanBuyBuff(b);
        if (err != null) return err;
        if (b.currency == BuffCurrency.Gold) SpendGold(b.price);
        else Data.diamonds -= b.price;
        if (b.fragments > 0) Data.fragments -= b.fragments;
        Data.buffs.Add(b.id);
        if (b.id == Buffs.PotionOfStamina) Data.stamina = Mathf.Min(MaxStamina, Data.stamina + Buffs.PotionMaxStamina);
        Save();
        return null;
    }

    // ================================================================== gold (cashback / golden touch)

    /// <summary>Spends gold; Gold Cashback returns 15%. Returns the cashback. Caller checks the balance first.</summary>
    public static int SpendGold(int cost)
    {
        if (cost <= 0) return 0;
        Data.gold -= cost;
        Data.goldSpent += cost;
        int back = Has(Buffs.GoldCashback) ? Mathf.FloorToInt(cost * Buffs.GoldCashbackRate) : 0;
        Data.gold += back;
        Data.cashbackEarned += back;
        return back;
    }

    /// <summary>Adds earned gold; Golden Touch gives +10%. Returns what was added.</summary>
    public static int EarnGold(int amount)
    {
        if (amount <= 0) return 0;
        int total = Has(Buffs.GoldenTouch) ? Mathf.RoundToInt(amount * (1f + Buffs.GoldenTouchBonus)) : amount;
        Data.gold += total;
        return total;
    }

    // ================================================================== currencies & orbs

    public static int GetOrbs(OrbType type)
    {
        switch (type)
        {
            case OrbType.Fusion: return Data.fusionOrbs;
            case OrbType.Element: return Data.elementOrbs;
            case OrbType.Talent: return Data.talentOrbs;
            case OrbType.Clone: return Data.cloneOrbs;
            default: return Data.godOrbs;
        }
    }

    public static void AddOrbs(OrbType type, int amount)
    {
        switch (type)
        {
            case OrbType.Fusion: Data.fusionOrbs = Mathf.Max(0, Data.fusionOrbs + amount); break;
            case OrbType.Element: Data.elementOrbs = Mathf.Max(0, Data.elementOrbs + amount); break;
            case OrbType.Talent: Data.talentOrbs = Mathf.Max(0, Data.talentOrbs + amount); break;
            case OrbType.Clone: Data.cloneOrbs = Mathf.Max(0, Data.cloneOrbs + amount); break;
            default: Data.godOrbs = Mathf.Max(0, Data.godOrbs + amount); break;
        }
    }

    public static string OrbName(OrbType type) =>
        type == OrbType.Fusion ? "Fusion Orb" : type == OrbType.Element ? "Element Orb" : type == OrbType.Talent ? "Talent Orb" : type == OrbType.Clone ? "Clone Orb" : "God Orb";

    /// <summary>Base shop price (God Orbs are not sold).</summary>
    public static int OrbPrice(OrbType type) =>
        type == OrbType.Fusion ? GameRules.FusionOrbPrice : type == OrbType.Element ? GameRules.ElementOrbPrice : type == OrbType.Talent ? GameRules.TalentOrbPrice
        : type == OrbType.Clone ? GameRules.CloneOrbPrice : 0;

    /// <summary>Shop price after Merchant's Favor.</summary>
    public static int OrbShopPrice(OrbType type)
    {
        int p = OrbPrice(type);
        return Has(Buffs.MerchantsFavor) ? Mathf.RoundToInt(p * (1f - Buffs.MerchantsFavorDiscount)) : p;
    }

    // ================================================================== cards

    static readonly Dictionary<string, Card> pictureArt = new Dictionary<string, Card>();

    /// <summary>
    /// The art of one card copy: the player's character (<see cref="CharacterCard"/>), unless that build has its own picture.
    /// The name comes from <see cref="CardName"/> (a build's own name, else the character's name).
    /// </summary>
    public static Card Art(CardInstance card, BuildData build = null)
    {
        if (card == null) return null;
        var b = build ?? card.build;
        string pic = b != null ? b.picture : null;
        if (string.IsNullOrEmpty(pic)) return CharacterCard;
        var ch = CharacterCard;
        if (!pictureArt.TryGetValue(pic, out var art) || art == null)
        {
            art = ScriptableObject.CreateInstance<Card>();
            art.hideFlags = HideFlags.HideAndDontSave;
            art.name = PlayerCardKey;
            pictureArt[pic] = art;
        }
        var sprite = PictureStore.Load(pic);
        var gallery = sprite == null ? PictureStore.GalleryCard(pic) : null;
        art.cardName = ch.cardName;
        art.cardImg = sprite != null ? sprite : gallery != null ? null : ch.cardImg; // a missing file falls back to the character
        art.imageUrl = gallery != null ? gallery.imageUrl : null;
        art.anime = "";
        return art;
    }

    /// <summary>Sets one card copy's own name and picture (empty = the character's) and saves.</summary>
    public static void EditBuild(BuildData build, string name, string picture)
    {
        if (build == null) return;
        build.name = CleanCardName(name);
        build.picture = picture ?? "";
        Save();
    }

    /// <summary>Every build in the save (cards and slots), e.g. to find the imported pictures in use.</summary>
    public static IEnumerable<BuildData> AllBuilds()
    {
        foreach (var c in Data.cards) if (c != null && c.build != null) yield return c.build;
        foreach (var s in Data.slots) if (s != null && s.build != null) yield return s.build;
    }

    public const int MaxCardNameLength = 18;

    /// <summary>Name shown for a card copy: the name given to that build, or the character's name.</summary>
    public static string CardName(CardInstance card, BuildData build)
    {
        var b = build ?? card?.build;
        if (b != null && !string.IsNullOrWhiteSpace(b.name)) return b.name;
        return CharacterCard.DisplayName; // the character's name (or the unsaved one while the Character screen is open)
    }

    /// <summary>Cleans a name typed by the player: no rich-text tags, no line breaks, at most MaxCardNameLength letters.</summary>
    public static string CleanCardName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        name = name.Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ").Trim();
        while (name.Contains("  ")) name = name.Replace("  ", " ");
        return name.Length > MaxCardNameLength ? name.Substring(0, MaxCardNameLength).Trim() : name;
    }

    /// <summary>Renames one card copy (its own build or one slot's build) and saves. Empty = back to the character's name.</summary>
    public static void RenameBuild(BuildData build, string name)
    {
        if (build == null) return;
        build.name = CleanCardName(name);
        Save();
    }

    public static CardInstance FindCard(int uid) => uid <= 0 ? null : Data.cards.FirstOrDefault(c => c.uid == uid);

    /// <summary>One stat Roll: bell curve within +-MaxDeviation (high rolls are rare).</summary>
    public static int RandomRoll(int tier) => GameRules.BellRoll(tier, UnityEngine.Random.Range);

    /// <summary>A fresh build: each stat rolled within +-MaxDeviation, element by Element Orb odds, a random talent.</summary>
    public static BuildData RandomBuild(CardRarity rarity, string talent = null, CardElement? element = null, string talent2 = null)
    {
        int tier = GameRules.Tier(rarity);
        var db = CardDatabase.Instance;
        if (string.IsNullOrEmpty(talent))
        {
            var t = db != null ? db.RandomTalent() : null;
            talent = t != null ? t.DisplayName : "";
        }
        var build = new BuildData
        {
            hp = RandomRoll(tier),
            atk = RandomRoll(tier),
            def = RandomRoll(tier),
            spd = RandomRoll(tier),
            element = element ?? ElementSystem.RollRandom(),
            talent = talent,
            talent2 = talent2 ?? ""
        };
        if (tier >= GameRules.MaxTier) EnsureGodTalents(build);
        else build.talent2 = "";
        return build;
    }

    /// <summary>God builds: talent = an active talent, talent2 = a passive one (keeps whatever already fits).</summary>
    public static void EnsureGodTalents(BuildData b)
    {
        var db = CardDatabase.Instance;
        if (b == null || db == null) return;
        var t1 = db.FindTalent(b.talent);
        var t2 = db.FindTalent(b.talent2);
        if (t1 != null && !t1.IsActive && (t2 == null || t2.IsActive)) { var tmp = t1; t1 = t2; t2 = tmp; }
        if (t1 == null || !t1.IsActive) t1 = db.RandomActive();
        if (t2 == null || t2.IsActive) t2 = db.RandomPassive();
        b.talent = t1 != null ? t1.DisplayName : b.talent;
        b.talent2 = t2 != null ? t2.DisplayName : "";
    }

    public static CardInstance AddCard(CardRarity rarity, BuildData build)
    {
        var d = data ?? Data;
        var card = new CardInstance
        {
            uid = d.nextUid++,
            key = PlayerCardKey,
            rarity = rarity,
            build = build ?? RandomBuild(rarity)
        };
        d.cards.Add(card);
        return card;
    }

    /// <summary>Kept for older callers: the art is ignored, every card is the player's character.</summary>
    public static CardInstance AddCard(Card art, CardRarity rarity, BuildData build) => AddCard(rarity, build);

    /// <summary>Rare Encounter: 3% chance an obtained card is one rarity higher, up to Ultra Rare.</summary>
    static CardRarity ObtainedRarity(CardRarity rarity, out bool upgraded)
    {
        upgraded = false;
        if (Has(Buffs.RareEncounter) && rarity < Buffs.RareEncounterMax && UnityEngine.Random.value < Buffs.RareEncounterChance)
        {
            upgraded = true;
            return rarity + 1;
        }
        return rarity;
    }

    static void RemoveCard(CardInstance card)
    {
        if (card == null) return;
        Data.cards.Remove(card);
        foreach (var s in Data.slots) if (s.cardUid == card.uid) s.cardUid = 0;
    }

    public static bool IsInSlot(int uid) => Data.slots.Any(s => s.unlocked && s.cardUid == uid);

    /// <summary>Locked by the player, in a build slot, or a clone: never fodder, never turned into materials or gold.</summary>
    public static bool IsProtected(CardInstance card) => card != null && (card.locked || IsInSlot(card.uid) || card.clone);

    public static int SlotOf(int uid)
    {
        for (int i = 0; i < Data.slots.Count; i++) if (Data.slots[i].unlocked && Data.slots[i].cardUid == uid) return i;
        return -1;
    }

    /// <summary>Every slot points at its card's own build (the same object), so a slot always shows the card as it is.</summary>
    static void SyncSlots()
    {
        foreach (var s in Data.slots)
        {
            if (!s.HasCard) continue;
            var c = FindCard(s.cardUid);
            if (c != null && c.build != null) s.build = c.build;
        }
    }

    // ================================================================== Clone Orb

    public static string CanClone(CardInstance card)
    {
        if (card == null) return "No card selected";
        if (Data.cloneOrbs < 1) return $"Needs 1 Clone Orb (shop: {GameRules.CloneOrbPrice:N0} gold)";
        return null;
    }

    /// <summary>Uses 1 Clone Orb: a new frozen copy of the card (same rarity, build and God Orb bonus).</summary>
    public static string CloneCard(CardInstance card, out CardInstance copy)
    {
        copy = null;
        string err = CanClone(card);
        if (err != null) return err;
        Data.cloneOrbs--;
        copy = new CardInstance
        {
            uid = Data.nextUid++, key = PlayerCardKey, rarity = card.rarity, build = card.build.Clone(),
            godBonus = card.godBonus, clone = true,
        };
        Data.cards.Add(copy);
        Save();
        return null;
    }

    public static string CanSellClone(CardInstance card)
    {
        if (card == null) return "No card selected";
        if (!card.clone) return "Only clones can be sold";
        if (card.locked) return "Unlock the clone first";
        if (IsInSlot(card.uid)) return "Take the clone out of its slot first";
        return null;
    }

    /// <summary>A clone sells for half a Clone Orb.</summary>
    public static string SellClone(CardInstance card, out int gold)
    {
        gold = 0;
        string err = CanSellClone(card);
        if (err != null) return err;
        RemoveCard(card);
        gold = GameRules.CloneSellValue;
        Data.gold += gold;
        Save();
        return null;
    }

    public static void ToggleLock(CardInstance card)
    {
        if (card == null) return;
        card.locked = !card.locked;
        Save();
    }

    // ================================================================== dismantle (Salvage Expert)

    public static int DismantleValue(CardInstance card) => card == null ? 0 : GameRules.DismantleGold(card.Tier);

    public static string CanDismantle(CardInstance card)
    {
        if (card == null) return "No card selected";
        if (card.clone) return "Clones can't be dismantled: SELL them instead";
        if (!Has(Buffs.SalvageExpert)) return "Buy the Salvage Expert buff to dismantle cards";
        if (IsProtected(card)) return "Locked or slotted cards can't be dismantled";
        return null;
    }

    public static string Dismantle(CardInstance card, out int gold)
    {
        gold = 0;
        string err = CanDismantle(card);
        if (err != null) return err;
        RemoveCard(card);
        gold = EarnGold(DismantleValue(card));
        Save();
        return null;
    }

    // ================================================================== God Orb

    public static string CanUseGodOrb(CardInstance card)
    {
        if (card == null) return "No card selected";
        if (card.clone) return "Clones are frozen: their stats can't change";
        if (card.rarity != CardRarity.God) return "God Orbs only work on God cards";
        if (card.godBonus >= GameRules.GodOrbMaxStacks) return $"This card already has the max +{GameRules.GodOrbMaxStacks}%";
        if (Data.godOrbs < 1) return "Needs 1 God Orb (God floor drops and diamond packs)";
        return null;
    }

    public static string UseGodOrb(CardInstance card, out bool success)
    {
        success = false;
        string err = CanUseGodOrb(card);
        if (err != null) return err;
        Data.godOrbs--;
        success = UnityEngine.Random.value < GameRules.GodOrbSuccess;
        if (success) card.godBonus++;
        Save();
        return null;
    }

    // ================================================================== build slots

    public static BuildSlot GetSlot(int index) => index >= 0 && index < Data.slots.Count ? Data.slots[index] : null;

    /// <summary>Diamond cost to unlock a slot, after Berserker.</summary>
    public static int SlotUnlockPrice(int index)
    {
        int cost = GameRules.SlotUnlockCost(index);
        return Has(Buffs.Berserker) ? Mathf.RoundToInt(cost * (1f - Buffs.BerserkerDiscount)) : cost;
    }

    public static string UnlockSlot(int index)
    {
        var slot = GetSlot(index);
        if (slot == null) return "No such slot";
        if (slot.unlocked) return null;
        int cost = SlotUnlockPrice(index);
        if (Data.diamonds < cost) return $"Needs {cost} diamonds";
        Data.diamonds -= cost;
        slot.unlocked = true;
        Save();
        return null;
    }

    /// <summary>Puts a card in a slot (taking it out of any other slot: a card lives in one slot only). A different
    /// <paramref name="build"/> (an unsaved reroll) becomes the card's build first.</summary>
    public static string SaveToSlot(int index, CardInstance card, BuildData build)
    {
        var slot = GetSlot(index);
        if (slot == null || card == null) return "Nothing to save";
        if (!slot.unlocked) return $"Slot {index + 1} is locked";
        if (build != null && build != card.build)
        {
            string err = KeepBuild(card, build, false);
            if (err != null) return err;
        }
        int from = SlotOf(card.uid);
        foreach (var other in Data.slots) if (other != slot && other.cardUid == card.uid) other.cardUid = 0;
        if (from >= 0 && from != index && Data.activeSlot == from) Data.activeSlot = index; // the main card keeps being main
        slot.cardUid = card.uid;
        slot.build = card.build;
        var active = GetSlot(Data.activeSlot);
        if (active == null || !active.unlocked || !active.HasCard) Data.activeSlot = index;
        Save();
        return null;
    }

    public static int ActiveSlot
    {
        get => ValidActiveSlot(Data.activeSlot);
        set
        {
            Data.activeSlot = ValidActiveSlot(value);
            Save();
        }
    }

    static int ValidActiveSlot(int index)
    {
        var slots = (data ?? Data).slots;
        if (index >= 0 && index < slots.Count && slots[index].unlocked && slots[index].HasCard) return index;
        for (int i = 0; i < slots.Count; i++) if (slots[i].unlocked && slots[i].HasCard) return i;
        return 0;
    }

    /// <summary>The fighter built from a slot (null if the slot is empty), with the combat buffs applied.</summary>
    public static CardRuntime SlotRuntime(int index)
    {
        var slot = GetSlot(index);
        if (slot == null || !slot.unlocked || !slot.HasCard) return null;
        var card = FindCard(slot.cardUid);
        if (card == null) return null;
        var rt = CardRuntime.ForBuild(card, card.build);
        ApplyCombatBuffs(rt);
        return rt;
    }

    public static void ApplyCombatBuffs(CardRuntime rt)
    {
        if (rt == null) return;
        if (Has(Buffs.TheFlash)) rt.evasion += Buffs.FlashEvasion;
        if (Has(Buffs.HeadHunter)) rt.critRate += Buffs.HeadHunterCrit;
        rt.secondWindChance = Has(Buffs.SecondWind) ? Buffs.SecondWindChance : 0f;
        rt.strongestHeroChance = Has(Buffs.StrongestHero) ? Buffs.StrongestHeroChance : 0f;
    }

    // ================================================================== rerolls (orb first, then gold; preview, then save to a slot)

    public static int StatRerollPrice(int tier)
    {
        int cost = GameRules.StatRerollCost(tier);
        return Has(Buffs.EfficientUpgrader) ? Mathf.RoundToInt(cost * (1f - Buffs.EfficientUpgraderDiscount)) : cost;
    }

    /// <summary>Gold paid for an element/talent reroll when you have no orb (the orb's price, -10% with Efficient Upgrader).</summary>
    public static int OrbRerollGoldPrice(OrbType type)
    {
        int cost = OrbPrice(type);
        return Has(Buffs.EfficientUpgrader) ? Mathf.RoundToInt(cost * (1f - Buffs.EfficientUpgraderDiscount)) : cost;
    }

    /// <summary>Makes an (unsaved) reroll the card's build: the slot that holds the card follows. Clones can't change.</summary>
    public static string KeepBuild(CardInstance card, BuildData build, bool save = true)
    {
        if (card == null || build == null) return "Nothing to keep";
        if (card.clone) return "Clones are frozen";
        if (build != card.build)
        {
            var b = build.Clone();
            b.name = card.build != null ? card.build.name : b.name;        // name and picture belong to the card, not the roll
            b.picture = card.build != null ? card.build.picture : b.picture;
            card.build = b;
            SyncSlots();
        }
        if (save) Save();
        return null;
    }

    /// <summary>Spends gold and returns a copy of <paramref name="from"/> with all 4 stats re-rolled. Null reason = ok.</summary>
    public static string RerollStats(CardInstance card, BuildData from, out BuildData result)
    {
        result = null;
        if (card == null || from == null) return "No card selected";
        if (card.clone) return "Clones can't be rerolled";
        int cost = StatRerollPrice(card.Tier);
        if (Data.gold < cost) return $"Needs {cost:N0} gold";
        SpendGold(cost);
        result = from.Clone();
        result.hp = RandomRoll(card.Tier);
        result.atk = RandomRoll(card.Tier);
        result.def = RandomRoll(card.Tier);
        result.spd = RandomRoll(card.Tier);
        Save();
        return null;
    }

    /// <summary>Uses 1 orb if you have one (no gold), otherwise pays the orb's gold price.</summary>
    static string PayOrbOrGold(OrbType type)
    {
        if (GetOrbs(type) > 0)
        {
            AddOrbs(type, -1);
            return null;
        }
        int cost = OrbRerollGoldPrice(type);
        if (Data.gold < cost) return $"Needs 1 {OrbName(type)} or {cost:N0} gold";
        SpendGold(cost);
        return null;
    }

    public static string RerollElement(CardInstance card, BuildData from, out BuildData result)
    {
        result = null;
        if (card == null || from == null) return "No card selected";
        if (card.clone) return "Clones can't be rerolled";
        string err = PayOrbOrGold(OrbType.Element);
        if (err != null) return err;
        result = from.Clone();
        result.element = ElementSystem.RollRandom();
        Save();
        return null;
    }

    public static string RerollTalent(CardInstance card, BuildData from, out BuildData result) => RerollTalent(card, from, TalentRerollMode.Random, out result);

    /// <summary>Talent reroll with a mode (Dec 2026, user): Random (1 orb; a God card rerolls both), and for 2 orbs: a God card keeps
    /// one talent and rerolls the other, or one talent becomes a random OTHER talent of its series or its species
    /// (Overload ATK / Overload DEF...). Each orb missing is paid with its gold price.</summary>
    public static string RerollTalent(CardInstance card, BuildData from, TalentRerollMode mode, out BuildData result)
    {
        result = null;
        if (card == null || from == null) return "No card selected";
        if (card.clone) return "Clones can't be rerolled";
        var db = CardDatabase.Instance;
        if (db == null || db.RandomTalent() == null) return "No talents in the database";
        var option = TalentRerollOptions(card, from).Find(o => o.mode == mode);
        if (option.mode != mode || option.label == null) return "This reroll isn't possible for this card";
        string err = PayOrbsOrGold(OrbType.Talent, option.orbs);
        if (err != null) return err;
        result = from.Clone();
        bool god = card.Tier >= GameRules.MaxTier;
        var first = db.FindTalent(from.talent);
        var second = god ? db.FindTalent(from.talent2) : null;
        switch (mode)
        {
            case TalentRerollMode.Random:
                if (god)
                {
                    // God: one reroll gives a new active AND a new passive
                    result.talent = db.RandomActive(true)?.DisplayName ?? result.talent;
                    result.talent2 = db.RandomPassive(true)?.DisplayName ?? result.talent2;
                }
                else result.talent = db.RandomTalent(true).DisplayName; // rerolls can give reroll-only talents (Aura Farming)
                break;
            case TalentRerollMode.KeepFirst: result.talent2 = PickOther(db, second, t => !t.IsActive)?.DisplayName ?? result.talent2; break;
            case TalentRerollMode.KeepSecond: result.talent = PickOther(db, first, t => t.IsActive)?.DisplayName ?? result.talent; break;
            case TalentRerollMode.SeriesFirst: result.talent = PickFrom(SeriesPool(db, first, god))?.DisplayName ?? result.talent; break;
            case TalentRerollMode.SeriesSecond: result.talent2 = PickFrom(SeriesPool(db, second, god))?.DisplayName ?? result.talent2; break;
            case TalentRerollMode.SpeciesFirst: result.talent = PickFrom(SpeciesPool(db, first, god))?.DisplayName ?? result.talent; break;
            case TalentRerollMode.SpeciesSecond: result.talent2 = PickFrom(SpeciesPool(db, second, god))?.DisplayName ?? result.talent2; break;
        }
        Save();
        return null;
    }

    /// <summary>The talent rerolls this card can use, cheapest first (the Random one always).</summary>
    public static List<TalentRerollOption> TalentRerollOptions(CardInstance card, BuildData build)
    {
        var list = new List<TalentRerollOption>();
        var db = CardDatabase.Instance;
        if (card == null || build == null || db == null) return list;
        bool god = card.Tier >= GameRules.MaxTier;
        var first = db.FindTalent(build.talent);
        var second = god ? db.FindTalent(build.talent2) : null;
        list.Add(new TalentRerollOption(TalentRerollMode.Random, god ? "Reroll both talents" : "Random talent", 1));
        if (god && first != null && second != null)
        {
            list.Add(new TalentRerollOption(TalentRerollMode.KeepFirst, $"Keep {first.DisplayName}, reroll {second.DisplayName}", 2));
            list.Add(new TalentRerollOption(TalentRerollMode.KeepSecond, $"Keep {second.DisplayName}, reroll {first.DisplayName}", 2));
        }
        if (SeriesPool(db, first, god).Count > 0)
            list.Add(new TalentRerollOption(TalentRerollMode.SeriesFirst, $"{first.DisplayName} > random {Talent.SeriesName(first.Series)} talent", 2));
        if (SeriesPool(db, second, god).Count > 0)
            list.Add(new TalentRerollOption(TalentRerollMode.SeriesSecond, $"{second.DisplayName} > random {Talent.SeriesName(second.Series)} talent", 2));
        var sp1 = SpeciesPool(db, first, god);
        if (sp1.Count > 0) list.Add(new TalentRerollOption(TalentRerollMode.SpeciesFirst, $"{first.DisplayName} > " + (sp1.Count == 1 ? sp1[0].DisplayName : $"random {TalentSpecies(first)} talent"), 2));
        var sp2 = SpeciesPool(db, second, god);
        if (sp2.Count > 0) list.Add(new TalentRerollOption(TalentRerollMode.SpeciesSecond, $"{second.DisplayName} > " + (sp2.Count == 1 ? sp2[0].DisplayName : $"random {TalentSpecies(second)} talent"), 2));
        return list;
    }

    /// <summary>A talent's species (Dec 2026): talents that differ only by ATK / DEF ("Overload ATK" and "Overload DEF" = "Overload"). Null = none.</summary>
    public static string TalentSpecies(Talent t)
    {
        if (t == null) return null;
        string n = t.DisplayName ?? "";
        if (n.EndsWith(" ATK") || n.EndsWith(" DEF")) return n.Substring(0, n.Length - 4);
        return null;
    }

    /// <summary>The other talents of a talent's series (a God card: the same kind, active or passive, so it keeps one of each).</summary>
    public static List<Talent> SeriesPool(CardDatabase db, Talent t, bool sameKind)
    {
        var list = new List<Talent>();
        if (db == null || t == null || t.Series == TalentSeries.None) return list;
        foreach (var o in db.talents)
            if (o != null && o != t && o.Series == t.Series && (!sameKind || o.IsActive == t.IsActive) && !list.Contains(o)) list.Add(o);
        return list;
    }

    /// <summary>The other talents of a talent's species (a God card: the same kind).</summary>
    public static List<Talent> SpeciesPool(CardDatabase db, Talent t, bool sameKind)
    {
        var list = new List<Talent>();
        string sp = TalentSpecies(t);
        if (db == null || sp == null) return list;
        foreach (var o in db.talents)
            if (o != null && o != t && TalentSpecies(o) == sp && (!sameKind || o.IsActive == t.IsActive) && !list.Contains(o)) list.Add(o);
        return list;
    }

    static Talent PickFrom(List<Talent> pool) => pool != null && pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : null;

    /// <summary>A random talent of a kind other than the current one (a God card's kept-one reroll never gives the same talent back).</summary>
    static Talent PickOther(CardDatabase db, Talent current, System.Predicate<Talent> kind) =>
        PickFrom(db.talents.FindAll(t => t != null && t != current && kind(t)));

    /// <summary>Pays n orbs: each orb you have is used, each one missing costs its gold price. Nothing is paid if it can't all be paid.</summary>
    static string PayOrbsOrGold(OrbType type, int n)
    {
        n = Mathf.Max(1, n);
        if (n == 1) return PayOrbOrGold(type);
        int have = Mathf.Min(n, GetOrbs(type));
        int gold = (n - have) * OrbRerollGoldPrice(type);
        if (Data.gold < gold) return have > 0 ? $"Needs {n} {OrbName(type)}s (or {OrbRerollGoldPrice(type):N0} gold for each missing one: {gold:N0} gold)" : $"Needs {n} {OrbName(type)}s or {gold:N0} gold";
        if (have > 0) AddOrbs(type, -have);
        if (gold > 0) SpendGold(gold);
        return null;
    }

    // ================================================================== fusion

    public static float FusionRate(int tier) => GameRules.FusionSuccessRate(tier, Has(Buffs.FusionFortune) ? Buffs.FusionFortuneBonus : 0f);

    /// <summary>Lucky Fusion: chance to get 1 orb back = 5% + 5% per orb used.</summary>
    public static float LuckyFusionChance(int orbsUsed) => Has(Buffs.LuckyFusion) ? Mathf.Min(1f, Buffs.LuckyFusionBase + Buffs.LuckyFusionPerOrb * orbsUsed) : 0f;

    /// <summary>Cards that can be fodder for <paramref name="main"/>: same rarity, not the main card, not locked / in a slot.</summary>
    public static List<CardInstance> FodderCandidates(CardInstance main)
    {
        if (main == null) return new List<CardInstance>();
        return Data.cards.Where(c => c != main && c.rarity == main.rarity && !IsProtected(c))
                         .OrderBy(c => c.build.TotalRoll).ToList();
    }

    public static string CanFuse(CardInstance main, IList<CardInstance> fodder, int materials = 0)
    {
        if (main == null) return "Pick a main card";
        if (main.clone) return "Clones can't be fused";
        if (!GameRules.CanFuseFrom(main.Tier)) return "God is the maximum rarity";
        if (main.rarity == CardRarity.Mythic && !GodUnlocked) return "GOD rarity is locked: buy the New Generation buff";
        fodder = fodder ?? new List<CardInstance>();
        if (materials < 0 || Materials(main.Tier) < materials) return $"Not enough {MaterialName(main.Tier)}s";
        if (fodder.Count + materials != GameRules.FusionFodderCount) return $"Needs {GameRules.FusionFodderCount} fodder (cards or {MaterialName(main.Tier)}s)";
        if (fodder.Distinct().Count() != fodder.Count) return "Pick two different fodder cards";
        foreach (var f in fodder)
        {
            if (f == null || f == main) return "Invalid fodder";
            if (f.rarity != main.rarity) return "Fodder must be the same rarity";
            if (IsProtected(f)) return "Locked or slotted cards can't be fodder";
        }
        int orbs = GameRules.FusionOrbCost(main.Tier);
        if (Data.fusionOrbs < orbs) return $"Needs {orbs} Fusion Orbs";
        return null;
    }

    /// <summary>Success: main card +1 rarity (Fusion Blessing: 3% for +2, never into Mythic/God); Roll, element, talent kept.
    /// Failure: both fodder and the orbs are lost (Fusion Protection: only 1 fodder). Lucky Fusion may refund 1 orb.</summary>
    public static FusionResult Fuse(CardInstance main, IList<CardInstance> fodder, int materials = 0, bool save = true)
    {
        fodder = fodder ?? new List<CardInstance>();
        if (CanFuse(main, fodder, materials) != null) return null;
        int tier = main.Tier;
        var result = new FusionResult
        {
            from = main.rarity,
            rate = FusionRate(main.Tier),
            orbsSpent = GameRules.FusionOrbCost(main.Tier)
        };
        Data.fusionOrbs -= result.orbsSpent;
        result.success = UnityEngine.Random.value < result.rate;
        var ordered = fodder.OrderBy(f => f.build.TotalRoll).ToList(); // the weakest goes first
        if (result.success)
        {
            foreach (var f in ordered) RemoveCard(f);
            Data.materials[tier] -= materials;
            result.fodderLost = ordered.Count + materials;
            int target = main.Tier + 1;
            if (Has(Buffs.FusionBlessing) && target + 1 <= (int)CardRarity.Legendary && UnityEngine.Random.value < Buffs.FusionBlessingChance)
            {
                target++;
                result.blessed = true;
            }
            main.rarity = (CardRarity)Mathf.Min(GameRules.MaxTier, target);
            if (main.Tier >= GameRules.MaxTier)
            {
                EnsureGodTalents(main.build);
                foreach (var s in Data.slots)
                    if (s.cardUid == main.uid && s.build != null) EnsureGodTalents(s.build);
            }
            Data.fusionsSucceeded++;
        }
        else
        {
            int total = ordered.Count + materials;
            int lose = Has(Buffs.FusionProtection) ? 1 : total;
            // Materials are lost first, then the weakest cards
            int matLost = Mathf.Min(materials, lose);
            Data.materials[tier] -= matLost;
            for (int i = 0; i < lose - matLost && i < ordered.Count; i++) RemoveCard(ordered[i]);
            result.fodderLost = lose;
            result.fodderSaved = total - lose;
            Data.fusionsFailed++;
        }
        if (UnityEngine.Random.value < LuckyFusionChance(result.orbsSpent))
        {
            Data.fusionOrbs++;
            result.orbRefund = true;
        }
        result.to = main.rarity;
        if (save) Save();
        return result;
    }

    // ================================================================== auto merge

    /// <summary>Fusion main for a tier: slotted/locked cards first (they rank up), then the best Roll.</summary>
    static CardInstance PickMain(int tier) =>
        Data.cards.Where(c => c.Tier == tier && !c.clone).OrderByDescending(c => IsInSlot(c.uid)).ThenByDescending(c => c.locked)
            .ThenByDescending(c => c.build.TotalRoll).FirstOrDefault();

    /// <summary>Upper bound if every fusion succeeds: (fusions, orbs, cards used as fodder) for the target and orb budget.</summary>
    public static (int fusions, int orbs, int cards) AutoMergeEstimate(CardRarity target, int maxOrbs)
    {
        int top = Mathf.Min((int)target, GodUnlocked ? GameRules.MaxTier : GameRules.MaxTier - 1);
        var free = new int[GameRules.MaxTier + 1];
        var guarded = new int[GameRules.MaxTier + 1];
        foreach (var c in Data.cards) { if (c.clone) continue; if (IsProtected(c)) guarded[c.Tier]++; else free[c.Tier]++; }
        var mats = (int[])Data.materials.Clone();
        int budget = Mathf.Min(Mathf.Max(0, maxOrbs), Data.fusionOrbs);
        int fusions = 0, orbs = 0, cards = 0;
        for (int t = 0; t < top; t++)
        {
            int cost = GameRules.FusionOrbCost(t);
            while (budget >= cost)
            {
                bool guardedMain = guarded[t] >= 1;
                int mainCost = guardedMain ? 0 : 1;
                if (free[t] - mainCost < 0) break;
                int fromMats = Mathf.Min(2, mats[t]);
                int fromCards = 2 - fromMats;
                if (free[t] - mainCost < fromCards) break;
                if (guardedMain) { guarded[t]--; guarded[t + 1]++; } else { free[t]--; free[t + 1]++; }
                free[t] -= fromCards;
                mats[t] -= fromMats;
                budget -= cost; orbs += cost; fusions++; cards += 2;
            }
        }
        return (fusions, orbs, cards);
    }

    /// <summary>
    /// Fuses automatically, lowest rarity first, until no card can reach the next rarity up to <paramref name="target"/>,
    /// the orb budget is used, or orbs run out. Locked and slotted cards are only ever the main card, never fodder.
    /// </summary>
    public static AutoMergeResult AutoMerge(CardRarity target, int maxOrbs)
    {
        var r = new AutoMergeResult();
        int top = Mathf.Min((int)target, GodUnlocked ? GameRules.MaxTier : GameRules.MaxTier - 1);
        bool progressed = true;
        while (progressed && r.attempts < 1000)
        {
            progressed = false;
            for (int t = 0; t < top; t++)
            {
                while (r.attempts < 1000)
                {
                    int cost = GameRules.FusionOrbCost(t);
                    if (r.orbsSpent - r.orbsRefunded + cost > maxOrbs) { r.stopReason = "orb budget reached"; break; }
                    if (Data.fusionOrbs < cost) { r.stopReason = "out of Fusion Orbs"; break; }
                    var main = PickMain(t);
                    if (main == null) break;
                    int mats = Mathf.Min(GameRules.FusionFodderCount, Materials(t)); // materials first, then cards
                    var fodder = FodderCandidates(main).Take(GameRules.FusionFodderCount - mats).ToList();
                    if (fodder.Count + mats < GameRules.FusionFodderCount) break;
                    var startRarity = main.rarity;
                    var res = Fuse(main, fodder, mats, false); // auto merge saves once at the end
                    if (res == null) break;
                    r.attempts++;
                    r.orbsSpent += res.orbsSpent;
                    r.fodderUsed += res.fodderLost;
                    r.fodderSaved += res.fodderSaved;
                    if (res.orbRefund) r.orbsRefunded++;
                    if (res.success)
                    {
                        r.successes++;
                        if (res.blessed) r.blessed++;
                        r.upgraded[main.uid] = r.upgraded.TryGetValue(main.uid, out var prev) ? (prev.from, main.rarity) : (startRarity, main.rarity);
                    }
                    else r.fails++;
                    progressed = true;
                }
            }
        }
        if (string.IsNullOrEmpty(r.stopReason)) r.stopReason = r.attempts == 0 ? "no cards to merge" : "nothing left to merge";
        Save();
        return r;
    }

    // ================================================================== gacha

    public static string CanOpenPack(PackDefinition pack)
    {
        if (pack == null) return "Unknown pack";
        if (pack.currency == PackCurrency.Gold && Data.gold < pack.price) return $"Needs {pack.price:N0} gold";
        if (pack.currency == PackCurrency.Diamonds && Data.diamonds < pack.price) return $"Needs {pack.price:N0} diamonds";
        return null;
    }

    public static List<PackItem> OpenPack(PackDefinition pack)
    {
        if (CanOpenPack(pack) != null) return null;
        if (pack.currency == PackCurrency.Gold) SpendGold(pack.price);
        else Data.diamonds -= pack.price;
        return OpenPackFree(pack);
    }

    /// <summary>Opens a pack without paying (prizes): the cards go to the collection (auto exchange applies).</summary>
    public static List<PackItem> OpenPackFree(PackDefinition pack, bool save = true)
    {
        if (pack == null) return new List<PackItem>();
        var items = new List<PackItem> { GiveCardItem(pack.guaranteed) };
        for (int i = 1; i < PackDefinition.ItemCount; i++)
        {
            var e = Packs.RollEntry(pack);
            if (e.type == RewardType.Card) items.Add(GiveCardItem(e.rarity));
            else
            {
                int amount = GiveCurrency(e.type, e.amount);
                items.Add(new PackItem { type = e.type, amount = amount });
            }
        }
        if (UnityEngine.Random.value < GameRules.GodOrbPackChance(pack.id))
        {
            Data.godOrbs++;
            items.Add(new PackItem { type = RewardType.GodOrb, amount = 1 });
        }
        Data.packsOpened++;
        if (save) Save();
        return items;
    }

    static PackItem GiveCardItem(CardRarity rarity)
    {
        rarity = ObtainedRarity(rarity, out _);
        var card = AddCard(rarity, RandomBuild(rarity));
        var item = new PackItem { type = RewardType.Card, amount = 1, rarity = rarity, card = card };
        if (ShouldAutoExchange(card)) { ExchangeCard(card, false); item.exchanged = true; }
        return item;
    }

    static int GiveCurrency(RewardType type, int amount)
    {
        switch (type)
        {
            case RewardType.Gold: return EarnGold(amount);
            case RewardType.Diamonds: Data.diamonds += amount; break;
            case RewardType.FusionOrb: Data.fusionOrbs += amount; break;
            case RewardType.ElementOrb: Data.elementOrbs += amount; break;
            case RewardType.TalentOrb: Data.talentOrbs += amount; break;
            case RewardType.GodOrb: Data.godOrbs += amount; break;
        }
        return amount;
    }

    // ================================================================== shop

    public static string BuyOrbs(OrbType type, int quantity)
    {
        if (type == OrbType.God) return "God Orbs can't be bought";
        if (OrbPrice(type) <= 0) return "Not for sale";
        quantity = Mathf.Max(1, quantity);
        int cost = OrbShopPrice(type) * quantity;
        if (Data.gold < cost) return $"Needs {cost:N0} gold";
        SpendGold(cost);
        AddOrbs(type, quantity);
        Save();
        return null;
    }

    // ================================================================== stamina (max 150 (+50 potion), +2 per 5 min (x2 Stamina Master), 5 per fight)

    public static int MaxStamina => GameRules.BaseMaxStamina + (Has(Buffs.PotionOfStamina) ? Buffs.PotionMaxStamina : 0);
    public static int StaminaPerTick => GameRules.BaseStaminaRegen * (Has(Buffs.StaminaMaster) ? Buffs.StaminaMasterRegen : 1);

    public static void UpdateStamina()
    {
        var d = data;
        if (d == null) return;
        long now = Now;
        int max = MaxStamina;
        if (d.staminaTimestamp <= 0 || d.staminaTimestamp > now) d.staminaTimestamp = now;
        if (d.stamina >= max) { d.staminaTimestamp = now; return; }
        long ticks = (now - d.staminaTimestamp) / StaminaRegenSeconds;
        if (ticks > 0)
        {
            d.stamina = (int)Math.Min(max, d.stamina + ticks * StaminaPerTick);
            d.staminaTimestamp += ticks * StaminaRegenSeconds;
            if (d.stamina >= max) d.staminaTimestamp = now;
        }
    }

    public static int SecondsToNextStamina
    {
        get
        {
            UpdateStamina();
            if (Data.stamina >= MaxStamina) return 0;
            return (int)Math.Max(0, StaminaRegenSeconds - (Now - Data.staminaTimestamp));
        }
    }

    public static bool TrySpendStamina(int amount)
    {
        UpdateStamina();
        if (Data.stamina < amount) return false;
        if (Data.stamina >= MaxStamina) Data.staminaTimestamp = Now;
        Data.stamina -= amount;
        Save();
        return true;
    }

    /// <summary>Adds stamina up to the max. Returns what was actually added.</summary>
    public static int AddStamina(int amount)
    {
        UpdateStamina();
        int before = Data.stamina;
        Data.stamina = Mathf.Min(MaxStamina, Data.stamina + Mathf.Max(0, amount));
        return Data.stamina - before;
    }

    public static void RefillStamina()
    {
        Data.stamina = Mathf.Max(Data.stamina, MaxStamina);
        Data.staminaTimestamp = Now;
        Save();
    }

    // ================================================================== materials (card exchange)

    static readonly string[] materialShort = { "Common", "Uncommon", "Rare", "SR", "UR", "Epic", "Legendary", "Mythic", "God" };

    public static string MaterialName(int tier) => $"{materialShort[Mathf.Clamp(tier, 0, materialShort.Length - 1)]} Material";
    public static int Materials(int tier) => Data.materials != null && tier >= 0 && tier < Data.materials.Length ? Data.materials[tier] : 0;
    public static int TotalMaterials => Data.materials != null ? Data.materials.Sum() : 0;

    public static string CanExchange(CardInstance card)
    {
        if (card == null) return "No card selected";
        if (card.clone) return "Clones can't become materials (SELL them instead)";
        if (card.locked) return "Unlock the card first";
        if (IsInSlot(card.uid)) return "This card is in a build slot";
        if (Data.cards.Count <= 1) return "You need to keep at least one card";
        return null;
    }

    /// <summary>Turns a card into 1 material of its rarity (fusion fodder that takes no collection space).</summary>
    public static string ExchangeCard(CardInstance card, bool save = true)
    {
        string err = CanExchange(card);
        if (err != null) return err;
        RemoveCard(card);
        Data.materials[card.Tier]++;
        if (save) Save();
        return null;
    }

    /// <summary>Cards that "exchange all up to maxTier" would turn into materials.</summary>
    public static List<CardInstance> ExchangeableCards(int maxTier) =>
        Data.cards.Where(c => c.Tier <= maxTier && !IsProtected(c)).ToList();

    /// <summary>Exchanges every unlocked, unslotted card up to maxTier. Returns materials gained per tier.</summary>
    public static int[] ExchangeAll(int maxTier)
    {
        var gained = new int[GameRules.MaxTier + 1];
        foreach (var c in ExchangeableCards(maxTier))
        {
            if (Data.cards.Count <= 1) break;
            RemoveCard(c);
            Data.materials[c.Tier]++;
            gained[c.Tier]++;
        }
        Save();
        return gained;
    }

    static bool ShouldAutoExchange(CardInstance card) =>
        card != null && Data.autoExchange && card.Tier <= Data.autoExchangeMaxTier && Data.cards.Count > 1;

    public static void SetAutoExchange(bool on, int maxTier)
    {
        Data.autoExchange = on;
        Data.autoExchangeMaxTier = Mathf.Clamp(maxTier, 0, GameRules.MaxTier);
        Save();
    }

    // ================================================================== test mode (editor / development builds)

    public static bool TestModeAvailable => Application.isEditor || Debug.isDebugBuild;

    /// <summary>Clears every floor of every LOC before the last one, so all 100 LOCs are open.</summary>
    public static string TestUnlockAllLocations()
    {
        var db = CardDatabase.Instance;
        if (db == null) return "No card database";
        int count = db.LocationCount;
        for (int loc = 1; loc < count; loc++) SetClearedFloors(loc, db.FloorCount(loc));
        GameSession.SelectedLocation = count;
        Save();
        return $"LOC 1-{count - 1} cleared: every LOC up to {count} is open";
    }

    /// <summary>Adds a God card (active + passive talent, good Roll) and puts it in the main slot.</summary>
    public static CardInstance TestGiveGodCard()
    {
        var build = RandomBuild(CardRarity.God);
        int dev = GameRules.MaxDeviation(GameRules.MaxTier);
        build.hp = build.atk = build.def = build.spd = dev / 2;
        var card = AddCard(CardRarity.God, build);
        if (!Data.buffs.Contains(Buffs.NewGeneration)) Data.buffs.Add(Buffs.NewGeneration);
        var slot = GetSlot(ActiveSlot);
        if (slot != null && slot.unlocked)
        {
            foreach (var other in Data.slots) if (other.cardUid == card.uid) other.cardUid = 0;
            slot.cardUid = card.uid;
            slot.build = card.build;
        }
        Save();
        return card;
    }

    public static void TestAddResources()
    {
        Data.gold += 1000000;
        Data.diamonds += 50000;
        Data.fusionOrbs += 200;
        Data.elementOrbs += 50;
        Data.talentOrbs += 50;
        Data.godOrbs += 20;
        Data.stamina = MaxStamina;
        Save();
    }

    // ================================================================== campaign progress

    public static int ClearedFloors(int location)
    {
        int i = location - 1;
        return i >= 0 && i < Data.clearedFloors.Count ? Data.clearedFloors[i] : 0;
    }

    static void SetClearedFloors(int location, int count)
    {
        while (Data.clearedFloors.Count < location) Data.clearedFloors.Add(0);
        Data.clearedFloors[location - 1] = count;
    }

    public static bool IsLocationCleared(int location)
    {
        var db = CardDatabase.Instance;
        int floors = db != null ? db.FloorCount(location) : 0;
        return floors > 0 && ClearedFloors(location) >= floors;
    }

    public static bool IsLocationUnlocked(int location) => location <= 1 || IsLocationCleared(location - 1);

    public static int HighestUnlockedLocation
    {
        get
        {
            var db = CardDatabase.Instance;
            int count = db != null ? db.LocationCount : 1;
            int loc = 1;
            while (loc < count && IsLocationCleared(loc)) loc++;
            return loc;
        }
    }

    public static bool IsFloorUnlocked(int location, int floor) => IsLocationUnlocked(location) && floor <= ClearedFloors(location) + 1;
    public static bool IsFloorCleared(int location, int floor) => floor <= ClearedFloors(location);

    public static int NextFloor(int location)
    {
        var db = CardDatabase.Instance;
        int floors = db != null ? db.FloorCount(location) : 1;
        return Mathf.Clamp(ClearedFloors(location) + 1, 1, Mathf.Max(1, floors));
    }

    // ================================================================== rewards

    public static float CardDropChance(Card enemy) =>
        enemy == null ? 0f : Mathf.Clamp01(GameRules.CardDropChance(enemy.rarity) + (Has(Buffs.HuntersInstinct) ? Buffs.HuntersInstinctBonus : 0f));

    /// <summary>Aura Farming (Dec 2026): adds (mul - 1) more of a win's gold, diamonds, fragments and orbs.
    /// A part that isn't whole is a chance for one more (+50% of 1 orb = 50% chance of a second one).</summary>
    public static void AuraRewards(BattleRewards r, float mul)
    {
        if (r == null || mul <= 1.0001f) return;
        float extra = mul - 1f;
        int More(int v)
        {
            if (v <= 0) return 0;
            float x = v * extra;
            int n = Mathf.FloorToInt(x);
            if (UnityEngine.Random.value < x - n) n++;
            return n;
        }
        int g = More(r.gold), d = More(r.diamonds), f = More(r.fragments), fo = More(r.fusionOrbs), eo = More(r.elementOrbs), to = More(r.talentOrbs), go = More(r.godOrbs);
        Data.gold += g; r.gold += g;
        Data.diamonds += d; r.diamonds += d;
        Data.fragments += f; r.fragments += f;
        Data.fusionOrbs += fo; r.fusionOrbs += fo;
        Data.elementOrbs += eo; r.elementOrbs += eo;
        Data.talentOrbs += to; r.talentOrbs += to;
        Data.godOrbs += go; r.godOrbs += go;
        r.lines.Add($"Aura Farming: rewards +{extra * 100f:0}%");
        r.notes.Add($"Aura Farming: +{extra * 100f:0}% rewards");
    }

    public static BattleRewards ApplyVictory(int location, int floor, float auraMul = 1f)
    {
        var r = new BattleRewards { victory = true };
        var db = CardDatabase.Instance;
        Card enemy = db != null ? db.GetFloorCard(location, floor) : null;

        r.firstClear = !IsFloorCleared(location, floor);
        if (r.firstClear)
        {
            SetClearedFloors(location, Mathf.Max(ClearedFloors(location), floor));
            r.locationCleared = IsLocationCleared(location);
        }

        r.gold = EarnGold(GameRules.FloorGold(location, floor));
        r.lines.Add($"+{r.gold:N0} Gold" + (Has(Buffs.GoldenTouch) ? " (Golden Touch)" : ""));
        int frags = FarmConfig.Current.FragmentsForWin(location);
        if (frags > 0)
        {
            Data.fragments += frags;
            r.fragments = frags;
            r.lines.Add($"+{frags} Fragments");
            r.notes.Add($"+{frags} Fragments (upgrade your Farm)");
        }
        if (Has(Buffs.GoldenTouch)) r.notes.Add("Golden Touch: +10% gold");

        // Card drop: always the player's own character, at the defeated enemy's rarity (with its talent and element)
        if (enemy != null && enemy.rarity != CardRarity.God && UnityEngine.Random.value < CardDropChance(enemy))
        {
            string talent = enemy.talent != null ? enemy.talent.DisplayName : null;
            var rarity = ObtainedRarity(enemy.rarity, out bool upgraded);
            r.droppedCard = AddCard(rarity, RandomBuild(rarity, talent, enemy.element, enemy.talent2 != null ? enemy.talent2.DisplayName : null));
            r.rareEncounter = upgraded;
            if (ShouldAutoExchange(r.droppedCard))
            {
                ExchangeCard(r.droppedCard, false);
                r.notes.Add($"Auto exchange: the card became 1 {MaterialName(r.droppedCard.Tier)}");
            }
            r.lines.Add($"CARD DROP: {CharacterName} ({CardStats.RarityName(rarity)})" + (upgraded ? " - Rare Encounter!" : ""));
            if (upgraded) r.notes.Add("Rare Encounter: the card came one rarity higher!");
        }
        if (UnityEngine.Random.value < GameRules.FusionOrbDropChance)
        {
            r.fusionOrbs = 1;
            Data.fusionOrbs += 1;
            r.lines.Add("+1 Fusion Orb");
        }
        if (Has(Buffs.TreasureHunter) && UnityEngine.Random.value < Buffs.TreasureHunterChance)
        {
            float roll = UnityEngine.Random.value;
            if (roll < 0.40f) { Data.fusionOrbs++; r.fusionOrbs++; r.lines.Add("Treasure: +1 Fusion Orb"); }
            else if (roll < 0.65f) { Data.elementOrbs++; r.elementOrbs++; r.lines.Add("Treasure: +1 Element Orb"); }
            else if (roll < 0.80f) { Data.talentOrbs++; r.talentOrbs++; r.lines.Add("Treasure: +1 Talent Orb"); }
            else { Data.diamonds += 10; r.diamonds += 10; r.lines.Add("Treasure: +10 Diamonds"); }
            r.notes.Add("Treasure Hunter found rare loot!");
        }
        if (enemy != null && enemy.rarity == CardRarity.God && UnityEngine.Random.value < GameRules.GodOrbEnemyDrop)
        {
            Data.godOrbs++;
            r.godOrbs++;
            r.lines.Add("+1 GOD ORB!");
        }

        // Stamina: +2 for a new floor, full refill when a new LOC opens, +2 Elixir
        if (r.firstClear) r.stamina += AddStamina(GameRules.StaminaNewFloor);
        if (Has(Buffs.Elixir)) { int e = AddStamina(Buffs.ElixirStamina); r.stamina += e; if (e > 0) r.notes.Add("Elixir: +2 stamina"); }
        if (r.locationCleared)
        {
            int before = Data.stamina;
            Data.stamina = Mathf.Max(Data.stamina, MaxStamina);
            Data.staminaTimestamp = Now;
            r.stamina += Data.stamina - before;
            r.lines.Add($"LOC {location} CLEARED! LOC {location + 1} unlocked - stamina refilled");
            r.notes.Add($"LOC {location} CLEARED! LOC {location + 1} unlocked and stamina refilled");
        }
        if (r.stamina > 0) r.lines.Add($"+{r.stamina} Stamina");
        AuraRewards(r, auraMul);

        Data.battlesWon++;
        Save();
        return r;
    }

    /// <summary>Returning Heroes: +1 stamina when defeated. Returns the stamina gained.</summary>
    public static int ApplyDefeat()
    {
        Data.battlesLost++;
        int gained = Has(Buffs.ReturningHeroes) ? AddStamina(Buffs.ReturningHeroesStamina) : 0;
        Save();
        return gained;
    }
}
