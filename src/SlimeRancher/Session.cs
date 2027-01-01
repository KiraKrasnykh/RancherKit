using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using RancherKit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private string Packages => Path.Combine(Paths.GameRootPath, "RancherKit", "Packages");
        private ProfileStore profiles;
        private Package active;
        private string sessionPath;
        private bool activationFailed;
        private readonly Dictionary<int, string> choices = new Dictionary<int, string>();
        private string pending, pendingLabel;
        private bool selectionError;

        private void BeginSession(Harmony harmony)
        {
            var root = Application.productName == "RancherKitDev"
                ? Path.Combine(Paths.GameRootPath, "RancherKit", "Profiles")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RancherKit", "SlimeRancher");
            studioRoot = Path.Combine(root, "original");
            profiles = new ProfileStore(root, Packages);
            try
            {
                var selected = profiles.Read();
                if (selected == null) { Logger.LogInfo("Session: original"); return; }
                var path = profiles.Prepare(selected);
                var target = AccessTools.Method(typeof(FileStorageProvider), "SavePath", Type.EmptyTypes);
                if (target == null || target.ReturnType != typeof(string))
                    throw new MissingMethodException("FileStorageProvider.SavePath");
                sessionPath = path;
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(Plugin), nameof(RouteStorage)));
                if (!String.Equals(target.Invoke(new FileStorageProvider(), null), path))
                    throw new InvalidOperationException("Storage routing failed");
                active = selected;
                Logger.LogInfo("Session: " + selected.Id);
            }
            catch (Exception ex)
            {
                sessionPath = null;
                activationFailed = true;
                Logger.LogError(ex);
            }
        }

        // All reads and writes, including the final save on quit, use the same path.
        private static bool RouteStorage(ref string __result)
        {
            if (instance.sessionPath == null) return true;
            __result = instance.sessionPath;
            return false;
        }

        private string Original => T("Original game", "Обычная игра");
        private string CampaignCaption()
        {
            if (activationFailed) return T("Profile error", "Сбой профиля");
            var title = T("Campaigns", "Кампании");
            if (active == null) return title;
            string id = active.Id.Length <= 10 ? active.Id : active.Id.Substring(0, 9) + "…";
            return title + " / " + id;
        }

        private void AddChoice(string id, string name)
        {
            bool current = id == (active?.Id ?? "") && !activationFailed;
            if (!current) choices[rows.Count] = id;
            rows.Add(name + (current ? T("    /    Active", "    /    Активна") : ""));
        }

        private void DrawChoice(int index, int y)
        {
            bool selectable = choices.TryGetValue(index, out var id);
            var row = Box("Row", 0, y, 748, 52, new Color32(43, 69, 92, 255));
            Label(rows[index], selectable ? -85 : 0, y, selectable ? 540 : 710, 22, Color.white);
            if (!selectable) return;
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = row;
            button.onClick.AddListener(() => { pending = id; pendingLabel = rows[index]; selectionError = false; Render(); });
            Label(T("Select", "Выбрать"), 286, y, 144, 21, Mint, true);
        }

        private void ConfirmSelection()
        {
            string target = pending == "" ? Original : pendingLabel + "  /  " + pending;
            Label(target, 0, 76, 740, 30, Mint, true);
            Label(T("The game will close. Start it again to switch profiles.",
                "Игра закроется. Запусти её снова для смены профиля."), 0, 8, 756, 23, Color.white, true);
            Label(T("Saves, settings and Continue are separate.",
                "Сохранения, настройки и «Продолжить» будут отдельными."), 0, -44, 756, 22, Color.white, true);
            if (selectionError) Label(T("Cannot select profile. Check the log.",
                "Профиль недоступен. Проверь журнал."), 0, -112, 730, 22, Mint, true);
            ActionButton(T("Cancel", "Отмена"), -284, () => Open(true));
            ActionButton(T("Choose & quit", "Выбрать и выйти"), 218, () =>
            {
                try
                {
                    profiles.Select(pending);
                    Logger.LogInfo("Selected for next start: " + (pending == "" ? "original" : pending));
                    Application.Quit();
                }
                catch (Exception ex) { Logger.LogError(ex); selectionError = true; Render(); }
            }, 312);
        }
    }
}
