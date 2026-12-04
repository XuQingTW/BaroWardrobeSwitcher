using System.IO;
using Barotrauma;
using MoonSharp.Interpreter;


///////////////////////////////////////////////////////
using vo = BaroWardrobeSwitcher.VisualOverride;
using c = Barotrauma.Character;
using b = bool;
using wp = BaroWardrobeSwitcher.WardrobePersistence;
///////////////////////////////////////////////////////
namespace BaroWardrobeSwitcher
{
    public static class WAPI
    {
        //註冊的檔案名稱
        private const string RegisterFileName = "PersistentClientLook.txt";

        //註冊路徑
        private static string RegisterPath;

        internal static void Register(ContentPackage package)
        {
            string oldWorkingDirectoryPath = Path.GetFullPath(RegisterFileName);
            string packagePath = package == null
                ? null
                : Path.GetFullPath(Path.Combine(package.Dir, RegisterFileName));

            RegisterPath = File.Exists(packagePath)
                ? packagePath
                : oldWorkingDirectoryPath;
            UserData.RegisterType(typeof(WAPI));
        }

        internal static void UnRegister()
        {
            UserData.UnregisterType(typeof(WAPI), true);
            RegisterPath = null;
        }

        public static string ReadLegacyClientLook()
        {
            if (!File.Exists(RegisterPath))
                return null;

            using var reader = File.OpenText(RegisterPath);
            return reader.ReadLine() ?? string.Empty;
        }

        //遷移
        public static bool SaveMigratedClientLook(string encoded) =>
            WardrobePersistence.SaveMigratedClientLook(encoded, RegisterPath);


        public static bool QuarantineLegacyClientLook() =>
            WardrobePersistence.QuarantineLegacyClientLook(RegisterPath);

        public static string GetVersion() => VisualOverride.GetVersion();
        public static bool IsReady() => VisualOverride.IsReady();
        public static string GetReadinessStatus() => VisualOverride.GetReadinessStatus();
        public static string GetCharacterDebugStatus(Character character) =>
            VisualOverride.GetCharacterDebugStatus(character);
        public static string GetPanelKeyName() => VisualOverride.GetPanelKeyName();
        public static bool GetHideHuskVisuals() => VisualOverride.GetHideHuskVisuals();
        public static bool SetHideHuskVisuals(bool enabled) => VisualOverride.SetHideHuskVisuals(enabled);
        public static bool GetUnequipOnSave() => VisualOverride.GetUnequipOnSave();
        public static bool SetUnequipOnSave(bool enabled) => VisualOverride.SetUnequipOnSave(enabled);

        public static bool GetHideEmptySlotEquipment() =>
            VisualOverride.GetHideEmptySlotEquipment();
        public static bool SetHideEmptySlotEquipment(bool enabled) =>
            vo.SetHideEmptySlotEquipment(enabled);
        public static bool GetOverrideGeneSplicerAppearance() =>
            vo.GetOverrideGeneSplicerAppearance();

        public static bool SetOverrideGeneSplicerAppearance(bool enabled) =>
            vo.SetOverrideGeneSplicerAppearance(enabled);

        public static void ClearAll() => vo.ClearAll();
        public static void ClearCharacter(Character character) => vo.ClearCharacter(character);
        public static void PruneStaleCharacters() => VisualOverride.PruneStaleCharacters();
        public static void RestoreItemVisuals() => vo.RestoreItemVisuals();
        public static void RestoreCharacterItemVisuals(Character character) => vo.RestoreCharacterItemVisuals(character);
        public static bool BeginFashionTransaction(Character character) => vo.BeginFashionTransaction(character);
        public static bool AbortFashionTransaction(Character character) => vo.AbortFashionTransaction(character);
        public static bool CommitFashionTransaction(Character character) => vo.CommitFashionTransaction(character);
        public static bool CanReuseCapturedFashion(Character character) => vo.CanReuseCapturedFashion(character);
        public static bool CaptureEmptyFashion(Character character) => vo.CaptureEmptyFashion(character);
        public static int CaptureFashionItem(c character, Item item) => vo.CaptureFashionItem(character, item);
        public static int CaptureFashionPrefab(c character, string identifier) =>
            vo.CaptureFashionPrefab(character, identifier);
        public static int CaptureFashionPrefab(c character, string identifier, uint packedColor) =>
            vo.CaptureFashionPrefab(character, identifier, packedColor);
        public static bool SetFashionSlots(
            c character, string savedSlotsCsv, string emptySlotsCsv, bool forceHideEmptySlots = false) =>
                vo.SetFashionSlots(character, savedSlotsCsv, emptySlotsCsv, forceHideEmptySlots);

        public static bool SetAttachmentVisibility(c character, int forceHideMask, int forceShowMask) =>
            vo.SetAttachmentVisibility(character, forceHideMask, forceShowMask);
        public static bool SetUseFashionMovementAnimations(c character, b enabled) =>
            vo.SetUseFashionMovementAnimations(character, enabled);
        public static bool SetUseFashionFootstepSounds(c character, b enabled) =>
            vo.SetUseFashionFootstepSounds(character, enabled);
        public static bool ApplyFashionItemVisual(c character, Item item, bool carrier) =>
            vo.ApplyFashionItemVisual(character, item, carrier);
        public static bool RemoveFashionItemVisual(c character, Item item) =>
            vo.RemoveFashionItemVisual(character, item);
        public static bool ActivateFashionVisual(c character) =>
            vo.ActivateFashionVisual(character);
        public static bool IsDivingSuitItem(Item item) => vo.IsDivingSuitItem(item);
        public static string GetLastError() =>  WardrobePersistence.GetLastError();
        public static string GetClientLookPath() => wp.GetClientLookPath();
        public static bool ClientLookFileExists() => wp.ClientLookFileExists();
        public static string LoadClientLook() => wp.LoadClientLook();
        public static bool SaveClientLook(string encodedLook) => wp.SaveClientLook(encodedLook);
        public static bool ClearClientLook() => wp.ClearClientLook();

        public static string GetSinglePlayerProfilesPath() =>
            wp.GetSinglePlayerProfilesPath();
        public static bool GetSinglePlayerTransferEnabled() =>
            wp.GetSinglePlayerTransferEnabled();
        public static bool SetSinglePlayerTransferEnabled(b enabled) =>
            wp.SetSinglePlayerTransferEnabled(enabled);
        public static bool TryImportLegacyClientLook(string campaignKey, string characterKey, string displayName) =>
            wp.TryImportLegacyClientLook(campaignKey, characterKey, displayName);
        public static string LoadSinglePlayerProfile(string campaignKey, string characterKey) =>
            wp.LoadSinglePlayerProfile(campaignKey, characterKey);
        public static bool SaveSinglePlayerProfile(
            string campaignKey, string characterKey, string displayName, string encodedLook
        ) =>
            wp.SaveSinglePlayerProfile(campaignKey, characterKey, displayName, encodedLook);
        public static bool DeleteSinglePlayerProfile(string campaignKey, string characterKey) =>
            wp.DeleteSinglePlayerProfile(campaignKey, characterKey);
        public static string LoadDivingProfile(string profileKey) =>
            wp.LoadDivingProfile(profileKey);
        public static bool SaveDivingProfile(string profileKey, int mode, string encodedLook) =>
            wp.SaveDivingProfile(profileKey, mode, encodedLook);
        public static string GetPath() => WardrobeFileLogger.GetPath();
        public static bool Write(string level, string message) => WardrobeFileLogger.Write(level, message);
        public static void TraceGeneration(string stage, string details) =>
            WardrobeFileLogger.TraceGeneration(stage, details);
        public static void ObserveGenerationState() =>
            WardrobeFileLogger.ObserveGenerationState();

    }
}
