using System;
using System.Collections.Generic;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.UI.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.UI
{
    /// <summary>
    /// UI Toolkit view of the shell. Rebuilds the visible screen when the menu state changes (event driven, never per
    /// frame). Uses only theme classes (docs/systems/ui.md), so high contrast, colour-vision variants and UI scale apply.
    /// Navigation: every interactive element is focusable; choice/toggle rows also react to left/right.
    /// </summary>
    sealed class UiShellView
    {
        public const string PanelResource = "HollowBelowUI/HB_PanelSettings";
        const string Channel = "UI.Shell";

        readonly UiShellService m_Service;
        GameObject m_Root;
        UIDocument m_Document;
        PanelSettings m_FallbackPanel;
        VisualElement m_Screen;
        ShellScreen m_Shown = (ShellScreen)(-1);
        OptionPage m_Page = OptionPage.Graphics;
        string m_FocusName;

        public UiShellView(UiShellService service) => m_Service = service;

        public void Create(IServiceRegistry registry)
        {
            m_Root = new GameObject("[HollowBelow] UI Shell");
            UnityEngine.Object.DontDestroyOnLoad(m_Root);
            m_Root.SetActive(false);
            m_Document = m_Root.AddComponent<UIDocument>();
            var panel = Resources.Load<PanelSettings>(PanelResource);
            if (panel == null)
            {
                Log.Warning(Channel, "PanelSettings '" + PanelResource + "' not found – run Hollow Below > UI > Generate Theme Assets. Using an unthemed fallback.");
                m_FallbackPanel = ScriptableObject.CreateInstance<PanelSettings>();
                m_FallbackPanel.hideFlags = HideFlags.DontSave;
                m_FallbackPanel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                m_FallbackPanel.referenceResolution = new Vector2Int(UiThemeRules.ReferenceWidth, UiThemeRules.ReferenceHeight);
                m_FallbackPanel.match = UiThemeRules.MatchWidthOrHeight;
                panel = m_FallbackPanel;
            }
            m_Document.panelSettings = panel;
            m_Document.sortingOrder = 1000; // above HUD and story overlays
            var themed = m_Root.AddComponent<ThemedDocument>();
            m_Root.SetActive(true);
            // Created during bootstrap (Game.IsReady is still false): bind to the theme service explicitly.
            if (registry.TryResolve(out UiThemeService theme)) themed.Bind(theme);
        }

        public void Destroy()
        {
            if (m_Root != null) UnityEngine.Object.Destroy(m_Root);
            if (m_FallbackPanel != null) UnityEngine.Object.Destroy(m_FallbackPanel);
            m_Root = null;
        }

        public void SelectPage(OptionPage page) => m_Page = page;

        public void Show(ShellScreen screen)
        {
            if (m_Document == null) return;
            var root = m_Document.rootVisualElement;
            if (root == null) return;
            if (screen != ShellScreen.Options) m_FocusName = null;
            m_Screen?.RemoveFromHierarchy();
            m_Screen = null;
            m_Shown = screen;
            if (screen == ShellScreen.None) return;

            m_Screen = new VisualElement { name = "hb-shell-" + screen };
            m_Screen.AddToClassList("hb-screen");
            m_Screen.style.position = Position.Absolute;
            m_Screen.style.left = 0; m_Screen.style.right = 0; m_Screen.style.top = 0; m_Screen.style.bottom = 0;
            m_Screen.style.justifyContent = Justify.Center;
            m_Screen.style.alignItems = Align.Center;
            root.Add(m_Screen);

            Focusable first = null;
            switch (screen)
            {
                case ShellScreen.Warning: first = BuildWarning(); break;
                case ShellScreen.MainMenu: first = BuildMainMenu(); break;
                case ShellScreen.Pause: first = BuildPause(); break;
                case ShellScreen.Options: first = BuildOptions(); break;
                case ShellScreen.Load: first = BuildLoad(); break;
                case ShellScreen.Confirm: first = BuildConfirm(); break;
                case ShellScreen.Busy: BuildBusy(); break;
            }
            if (first != null) m_Screen.schedule.Execute(() => first.Focus());
        }

        // ------------------------------------------------------------ building blocks

        string T(string key) => m_Service.T(key);

        VisualElement Panel(string titleKey, float width = 640f)
        {
            var panel = new VisualElement();
            panel.AddToClassList("hb-panel");
            panel.style.width = width;
            panel.style.maxHeight = Length.Percent(90);
            if (titleKey != null) panel.Add(Text(T(titleKey), "hb-text-title"));
            m_Screen.Add(panel);
            return panel;
        }

        static Label Text(string text, string cls)
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        Button AddButton(VisualElement parent, string labelKey, Action onClick, bool enabled = true, string name = null)
        {
            var b = new Button(onClick) { text = T(labelKey), name = name ?? labelKey };
            b.AddToClassList("hb-button");
            b.SetEnabled(enabled);
            parent.Add(b);
            return b;
        }

        // ------------------------------------------------------------ screens

        Focusable BuildWarning()
        {
            var p = Panel("ui.shell.warning.title", 900f);
            p.AddToClassList("hb-warning-card");
            p.Add(Text(T("ui.shell.warning.content"), "hb-text-body"));
            p.Add(Text(T("ui.shell.warning.photosensitivity"), "hb-text-warning"));
            var ok = AddButton(p, "ui.shell.warning.continue", () => m_Service.AcknowledgeWarning(false));
            AddButton(p, "ui.shell.warning.accessibility", () => m_Service.AcknowledgeWarning(true));
            return ok;
        }

        Focusable BuildMainMenu()
        {
            var p = Panel(null, 520f);
            var title = Text("THE HOLLOW BELOW", "hb-text-display");
            p.Add(title);
            string slot = m_Service.ContinueSlot;
            bool flow = m_Service.FlowAvailable;
            var cont = AddButton(p, "ui.shell.main.continue", () => m_Service.Do(n => n.Continue(slot)), flow && slot != null);
            var neu = AddButton(p, "ui.shell.main.new_game", () => m_Service.Do(n => n.NewGame(m_Service.SavesExist)), flow);
            AddButton(p, "ui.shell.main.load", () => m_Service.Do(n => n.OpenLoad()), flow);
            AddButton(p, "ui.shell.main.options", () => m_Service.Do(n => n.OpenOptions()));
            AddButton(p, "ui.shell.main.quit", () => m_Service.Do(n => n.Quit()));
            if (m_Service.ShowFlowError) p.Add(Text(T("ui.shell.error.flow_failed"), "hb-text-danger"));
            return cont.enabledSelf ? cont : neu;
        }

        Focusable BuildPause()
        {
            var p = Panel("ui.shell.pause.title", 520f);
            var resume = AddButton(p, "ui.shell.pause.resume", () => m_Service.Do(n => n.Resume()));
            AddButton(p, "ui.shell.pause.load", () => m_Service.Do(n => n.OpenLoad()), m_Service.FlowAvailable);
            AddButton(p, "ui.shell.pause.options", () => m_Service.Do(n => n.OpenOptions()));
            AddButton(p, "ui.shell.pause.main_menu", () => m_Service.Do(n => n.ReturnToMainMenu()), m_Service.FlowAvailable);
            AddButton(p, "ui.shell.pause.quit", () => m_Service.Do(n => n.Quit()));
            return resume;
        }

        Focusable BuildLoad()
        {
            var p = Panel("ui.shell.load.title", 760f);
            var slots = m_Service.SaveSlots();
            var list = new ScrollView(ScrollViewMode.Vertical);
            p.Add(list);
            Focusable first = null;
            if (slots.Count == 0) list.Add(Text(T("ui.shell.load.empty"), "hb-text-secondary"));
            foreach (var info in slots)
            {
                var (key, arg) = UiShellStrings.SlotTitle(info.SlotId);
                string title = arg != null ? string.Format(T(key), arg) : T(key);
                string when = UiShellStrings.FormatSavedAt(info.SavedAtUtc, TimeZoneInfo.Local, m_Service.Language);
                string time = string.Format(T("ui.shell.load.playtime"), UiShellStrings.FormatPlaytime(info.PlaytimeSeconds));
                string id = info.SlotId;
                var b = new Button(() => m_Service.Do(n => n.LoadSlot(id))) { name = "slot-" + id, text = title + "   " + when + "   " + time };
                b.AddToClassList("hb-button");
                list.Add(b);
                if (first == null) first = b;
            }
            var back = AddButton(p, "ui.shell.back", () => m_Service.Do(n => n.Back()));
            return first ?? back;
        }

        Focusable BuildConfirm()
        {
            string key;
            switch (m_Service.Navigator.PendingConfirm)
            {
                case ConfirmAction.NewGameOverSaves: key = "ui.shell.confirm.new_game"; break;
                case ConfirmAction.ReturnToMainMenu: key = "ui.shell.confirm.main_menu"; break;
                case ConfirmAction.LoadFromPause: key = "ui.shell.confirm.load"; break;
                default: key = "ui.shell.confirm.quit"; break;
            }
            var p = Panel(null, 640f);
            p.Add(Text(T(key), "hb-text-body"));
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            p.Add(row);
            var yes = AddButton(row, "ui.shell.confirm.yes", () => m_Service.Do(n => n.Confirm()));
            yes.AddToClassList("hb-button--danger");
            var no = AddButton(row, "ui.shell.confirm.no", () => m_Service.Do(n => n.CancelConfirm()));
            return no; // the safe answer is focused
        }

        void BuildBusy()
        {
            var p = Panel(null, 360f);
            p.Add(Text(T("ui.shell.busy"), "hb-text-title"));
        }

        // ------------------------------------------------------------ options

        Focusable BuildOptions()
        {
            var p = Panel("ui.shell.options.title", 1100f);
            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.flexWrap = Wrap.Wrap;
            p.Add(tabs);
            Focusable firstTab = null, focus = null;
            foreach (OptionPage page in Enum.GetValues(typeof(OptionPage)))
            {
                var captured = page;
                var tab = AddButton(tabs, "ui.shell.options.page." + page.ToString().ToLowerInvariant(), () => { m_Page = captured; m_FocusName = "tab-" + captured; Show(ShellScreen.Options); }, true, "tab-" + page);
                if (page == m_Page) tab.AddToClassList("hb-button--active");
                if (firstTab == null) firstTab = tab;
                if (m_FocusName == tab.name) focus = tab;
            }

            var list = new ScrollView(ScrollViewMode.Vertical);
            list.style.flexGrow = 1;
            p.Add(list);
            foreach (var o in m_Service.Options)
            {
                if (o.Page != m_Page || !o.IsVisible(m_Service.ReadBool)) continue;
                var control = BuildRow(list, o);
                if (control != null && m_FocusName == o.Key) focus = control;
            }

            var footer = new VisualElement();
            footer.style.flexDirection = FlexDirection.Row;
            p.Add(footer);
            AddButton(footer, "ui.shell.options.reset_page", () => { m_Service.ResetPage(m_Page); Show(ShellScreen.Options); });
            AddButton(footer, "ui.shell.back", () => { m_Service.SaveSettings(); m_Service.Do(n => n.Back()); });
            return focus ?? firstTab;
        }

        Focusable BuildRow(VisualElement list, OptionDescriptor o)
        {
            var row = new VisualElement();
            row.AddToClassList("hb-option-row");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            var label = new Label(T(o.LabelKey));
            row.Add(label);
            list.Add(row);

            Focusable control;
            switch (o.Control)
            {
                case OptionControl.Toggle:
                {
                    bool on = m_Service.ReadNumber(o) > 0.5f;
                    var b = new Button(() => Change(o, on ? 0f : 1f, null)) { name = o.Key, text = T(on ? "ui.shell.on" : "ui.shell.off") };
                    b.AddToClassList("hb-button");
                    Steppable(b, dir => Change(o, dir > 0 ? 1f : 0f, null));
                    row.Add(b);
                    control = b;
                    break;
                }
                case OptionControl.Slider:
                {
                    float value = o.Normalize(m_Service.ReadNumber(o));
                    var s = new Slider(o.Min, o.Max) { name = o.Key, value = value };
                    s.style.flexGrow = 1;
                    var valueLabel = new Label(o.FormatValue(value));
                    valueLabel.AddToClassList("hb-option-hint");
                    s.RegisterValueChangedCallback(e =>
                    {
                        float v = o.Normalize(e.newValue);
                        valueLabel.text = o.FormatValue(v);
                        m_Service.Write(o, v, null);
                    });
                    row.Add(s);
                    row.Add(valueLabel);
                    control = s;
                    break;
                }
                case OptionControl.Choice:
                {
                    int index = o.ChoiceIndex(m_Service.ReadNumber(o), o.Kind == SettingInput.KindString ? m_Service.ReadString(o) : null);
                    var b = new Button(() => Step(o, index, +1)) { name = o.Key, text = T(o.Choices[index].LabelKey) };
                    b.AddToClassList("hb-button");
                    Steppable(b, dir => Step(o, index, dir));
                    row.Add(b);
                    control = b;
                    break;
                }
                default:
                {
                    var b = new Button(() => Change(o, 0f, o.ActionValue)) { name = o.Key, text = T(o.ActionLabelKey) };
                    b.AddToClassList("hb-button");
                    row.Add(b);
                    control = b;
                    break;
                }
            }
            if (UiShellStrings.Has(o.HintKey)) list.Add(Text(T(o.HintKey), "hb-option-hint"));
            return control;
        }

        void Step(OptionDescriptor o, int index, int dir)
        {
            int n = o.Choices.Length;
            int next = ((index + dir) % n + n) % n;
            var c = o.Choices[next];
            Change(o, c.Number, c.Text);
        }

        void Change(OptionDescriptor o, float number, string text)
        {
            m_Service.Write(o, number, text);
            m_FocusName = o.Key;
            Show(ShellScreen.Options); // dependencies (e.g. custom settings) may show/hide rows
        }

        /// <summary>Left/right on a focused element changes its value instead of moving focus (gamepad d-pad, arrows).</summary>
        static void Steppable(VisualElement element, Action<int> step)
        {
            element.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.direction != NavigationMoveEvent.Direction.Left && e.direction != NavigationMoveEvent.Direction.Right) return;
                step(e.direction == NavigationMoveEvent.Direction.Right ? 1 : -1);
                e.StopPropagation();
                element.focusController?.IgnoreEvent(e);
            });
        }
    }
}
