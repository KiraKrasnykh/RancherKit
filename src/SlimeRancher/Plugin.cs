using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using RancherKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RancherKit.SlimeRancher
{
    [BepInPlugin(Id, "RancherKit", "0.0.1")]
    [BepInProcess("SlimeRancher.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private const string Id = "org.rancherkit.slimerancher";
        private static Plugin instance;
        private static readonly Color Ink = new Color32(27, 46, 66, 255);
        private static readonly Color Mint = new Color32(123, 241, 197, 255);
        private GameObject overlay, panel;
        private Button mods, campaigns;
        private TMP_FontAsset font;
        private bool ru, showingCampaigns;
        private int page;
        private const int PageSize = 5;
        private readonly List<string> rows = new List<string>();
        private string T(string en, string russian) => ru ? russian : en;

        private void Awake()
        {
            instance = this;
            var harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method(typeof(MainMenuUI), "Start"),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(MenuReady)));
            Logger.LogInfo("RancherKit ready / Unity " + Application.unityVersion);
            BeginTest();
        }

        partial void BeginTest();

        private static void MenuReady(MainMenuUI __instance)
        {
            try { instance.Attach(__instance); }
            catch (Exception ex) { instance.Logger.LogError(ex); }
        }

        private void Attach(MainMenuUI menu)
        {
            var template = menu.transform.Find("StandardModePanel/OptionsButton");
            if (!template || !template.GetComponent<Button>() || !template.GetComponentInChildren<TMP_Text>(true))
            {
                Logger.LogWarning("Unsupported menu layout. No controls added.");
                return;
            }
            panel = template.parent.gameObject;
            if (panel.transform.Find("RK.Mods")) return;
            font = template.GetComponentInChildren<TMP_Text>(true).font;
            mods = CloneButton(template, "RK.Mods", false);
            campaigns = CloneButton(template, "RK.Campaigns", true);
            DetectLanguage();
            Logger.LogInfo("Main menu attached");
        }

        private Button CloneButton(Transform source, string key, bool campaign)
        {
            var obj = Instantiate(source.gameObject, source.parent, false);
            obj.name = key;
            obj.transform.SetSiblingIndex(source.GetSiblingIndex());
            foreach (var translator in obj.GetComponentsInChildren<XlateText>(true))
                DestroyImmediate(translator);
            var button = obj.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => Open(campaign));
            return button;
        }

        private void DetectLanguage()
        {
            if (!panel || !mods || !campaigns) return;
            var original = panel.transform.Find("OptionsButton");
            if (!original) return;
            var label = original.GetComponentInChildren<TMP_Text>(true).text;
            var russian = string.IsNullOrEmpty(label) ? Application.systemLanguage == SystemLanguage.Russian :
                label.Any(c => c >= 'А' && c <= 'я');
            if (ru == russian && mods.GetComponentInChildren<TMP_Text>(true).text == T("Mods", "Модификации")) return;
            ru = russian;
            mods.GetComponentInChildren<TMP_Text>(true).text = T("Mods", "Модификации");
            campaigns.GetComponentInChildren<TMP_Text>(true).text = T("Campaigns", "Кампании");
        }

        private void Update()
        {
            if (overlay)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) Close();
            }
            else if (panel && panel.activeInHierarchy && Time.frameCount % 20 == 0) DetectLanguage();
        }

        private void Open(bool campaign)
        {
            showingCampaigns = campaign;
            page = 0;
            rows.Clear();
            if (!campaign)
            {
                foreach (var plugin in Chainloader.PluginInfos.Values.OrderBy(x => x.Metadata.Name))
                    rows.Add(plugin.Metadata.Name + "   " + plugin.Metadata.Version + "    /    " +
                        (plugin.Instance ? T("Loaded", "Загружен") : T("No instance", "Нет экземпляра")));
                foreach (var error in Chainloader.DependencyErrors) rows.Add("!  " + error);
            }
            try
            {
                foreach (var p in Catalog.Discover(Path.Combine(Paths.GameRootPath, "RancherKit", "Packages")))
                {
                    if (p.Campaign != campaign) continue;
                    string status = p.State == Status.Invalid ? T("Invalid manifest", "Ошибка описания") :
                        p.State == Status.Duplicate ? T("Duplicate ID", "Повтор ID") :
                        p.State == Status.Disabled ? T("Disabled", "Отключён") :
                        T("Metadata only", "Только описание");
                    rows.Add(p.Label(ru) + "   " + p.Version + "    /    " + status);
                }
            }
            catch (Exception e) { Logger.LogError(e); rows.Add(T("Catalog unavailable", "Каталог недоступен")); }
            Render();
        }

        private void Close()
        {
            if (overlay) { overlay.SetActive(false); Destroy(overlay); }
            overlay = null;
            if (panel) panel.SetActive(true);
        }

        private void Render()
        {
            Close();
            try
            {
                overlay = new GameObject("RK.Catalog", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = overlay.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;
                var scaler = overlay.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.matchWidthOrHeight = Screen.width * 9 < Screen.height * 16 ? 0f : 1f;
                Box("Backdrop", 0, 0, 6000, 6000, new Color32(10, 26, 42, 195));
                Box("Sheet", 0, 0, 840, 566, Ink);
                Label("RANCHERKIT    /    0.0.1", -204, 229, 330, 21, Mint);
                Label(showingCampaigns ? T("Campaigns", "Кампании") : T("Mods", "Модификации"),
                    -40, 176, 660, 40, Color.white);
                if (rows.Count == 0)
                    Label(T("No campaigns found", "Кампании не найдены"), 0, 20, 740, 26, Color.white, true);
                for (int i = 0; i < PageSize && i + page * PageSize < rows.Count; i++)
                {
                    int y = 106 - 59 * i;
                    Box("Row", 0, y, 748, 52, new Color32(43, 69, 92, 255));
                    Label(rows[page * PageSize + i], 0, y, 710, 22, Color.white);
                }
                ActionButton(T("Back", "Назад"), -284, Close);
                if (page > 0) ActionButton(T("Previous", "Ранее"), 0, () => { page--; Render(); });
                if ((page + 1) * PageSize < rows.Count)
                    ActionButton(T("Next", "Далее"), 284, () => { page++; Render(); });
                panel.SetActive(false);
                Logger.LogInfo($"Catalog: campaigns={showingCampaigns}, ru={ru}, entries={rows.Count}");
            }
            catch (Exception e) { Close(); Logger.LogError(e); }
        }

        private RectTransform Rect(string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(overlay.transform, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private Image Box(string name, float x, float y, float w, float h, Color color)
        {
            var image = Rect(name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private void Label(string value, int x, int y, int width, int size, Color color, bool center = false)
        {
            var text = Rect("Label", x, y, width, 54).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.sizeDelta = new Vector2(width, 70);
            text.font = font;
            text.richText = false;
            text.raycastTarget = false;
            text.fontSize = size;
            text.color = color;
            text.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.8f;
            text.fontSizeMax = size;
            text.text = value;
        }

        private void ActionButton(string caption, int x, Action action)
        {
            var image = Box(caption, x, -211, 180, 56, Mint);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            Label(caption, x, -211, 170, 23, Ink, true);
        }
    }
}
