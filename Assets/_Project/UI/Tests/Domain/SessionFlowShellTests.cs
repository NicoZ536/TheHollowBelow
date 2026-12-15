using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using HollowBelow.Contracts.Flow;
using HollowBelow.Core.Events;
using HollowBelow.Core.Flow;
using HollowBelow.UI.Domain;
using NUnit.Framework;

namespace HollowBelow.UI.Tests
{
    /// <summary>R-10 (#110): menus drive the session only through ISessionFlow; tested with a fake flow.</summary>
    public class SessionFlowShellTests
    {
        /// <summary>Fake <see cref="ISessionFlow"/> with the documented semantics (refuses while busy, records calls).</summary>
        sealed class FakeSessionFlow : ISessionFlow
        {
            public readonly List<string> Calls = new List<string>();
            public bool Busy;
            public bool Accept = true;
            public string ContinueSlot;

            public bool IsBusy => Busy;

            public bool StartNewGame()
            {
                Calls.Add("new");
                return Accept && !Busy;
            }

            public bool LoadSlot(string slotId)
            {
                Calls.Add("load:" + slotId);
                return Accept && !Busy;
            }

            public string FindContinueSlot() => ContinueSlot;

            public void ReturnToMainMenu() => Calls.Add("menu");
        }

        /// <summary>Same one-line mapping as the runtime adapter UI.SessionFlowPort.</summary>
        sealed class Port : IShellFlowPort
        {
            readonly ISessionFlow m_Flow;
            public Port(ISessionFlow flow) => m_Flow = flow;
            public bool IsBusy => m_Flow.IsBusy;
            public bool StartNewGame() => m_Flow.StartNewGame();
            public bool LoadSlot(string slotId) => m_Flow.LoadSlot(slotId);
            public string FindContinueSlot() => m_Flow.FindContinueSlot();
            public void ReturnToMainMenu() => m_Flow.ReturnToMainMenu();
        }

        sealed class Rig
        {
            public readonly FakeSessionFlow Flow = new FakeSessionFlow();
            public readonly GameStateMachine State;
            public readonly ShellNavigator Navigator = new ShellNavigator(false);
            public readonly ShellController Controller;
            public int Quits;

            public Rig(GameState initial)
            {
                State = new GameStateMachine(new EventBus(), initial);
                Navigator.OnGameState(initial);
                Controller = new ShellController(Navigator, State, new Port(Flow), () => Quits++);
            }
        }

        [Test]
        public void Continue_LoadsTheContinueSlotThroughTheFlow()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Flow.ContinueSlot = SaveSlots.Checkpoint;
            string slot = rig.Controller.ContinueSlot;
            rig.Controller.Run(n => n.Continue(slot));
            CollectionAssert.AreEqual(new[] { "load:checkpoint" }, rig.Flow.Calls);
            Assert.IsFalse(rig.Controller.FlowError);
        }

        [Test]
        public void NewGame_WithSaves_IsConfirmedThenStarted()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Controller.Run(n => n.NewGame(true));
            CollectionAssert.IsEmpty(rig.Flow.Calls, "nothing happens before the confirmation");
            rig.Controller.Run(n => n.Confirm());
            CollectionAssert.AreEqual(new[] { "new" }, rig.Flow.Calls);
        }

        [Test]
        public void LoadFromLoadScreen_UsesFlow()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Navigator.OpenLoad();
            rig.Controller.Run(n => n.LoadSlot(SaveSlots.Manual(2)));
            CollectionAssert.AreEqual(new[] { "load:slot_2" }, rig.Flow.Calls);
        }

        [Test]
        public void RefusedRequest_ShowsError_ClearedByNextAction()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Flow.Accept = false;
            rig.Controller.Run(n => n.NewGame(false));
            Assert.IsTrue(rig.Controller.FlowError);
            rig.Controller.Run(n => { n.OpenOptions(); return ShellIntent.None; });
            Assert.IsFalse(rig.Controller.FlowError);
        }

        [Test]
        public void BusyFlow_IsNotCalledAgain()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Flow.Busy = true;
            rig.Controller.Run(n => n.NewGame(false));
            CollectionAssert.IsEmpty(rig.Flow.Calls);
            Assert.IsTrue(rig.Controller.FlowBusy);
            Assert.IsTrue(rig.Controller.FlowError);
        }

        [Test]
        public void SessionFlowFailed_SetsError()
        {
            var rig = new Rig(GameState.MainMenu);
            var failed = new SessionFlowFailed("zone timeout", "autosave");
            Assert.AreEqual("autosave", failed.SlotId);
            rig.Controller.OnFlowFailed();
            Assert.IsTrue(rig.Controller.FlowError);
        }

        [Test]
        public void PauseResumeAndReturnToMenu()
        {
            var rig = new Rig(GameState.Playing);
            rig.Controller.Execute(rig.Navigator.PauseButton());
            Assert.AreEqual(GameState.Paused, rig.State.Current);
            rig.Navigator.OnGameState(rig.State.Current);
            rig.Controller.Execute(rig.Navigator.PauseButton());
            Assert.AreEqual(GameState.Playing, rig.State.Current, "Esc on the pause menu resumes");
            rig.Navigator.OnGameState(rig.State.Current); // the runtime feeds every GameStateChanged

            rig.Controller.Execute(rig.Navigator.PauseButton());
            rig.Navigator.OnGameState(rig.State.Current);
            rig.Controller.Run(n => n.ReturnToMainMenu());
            rig.Controller.Run(n => n.Confirm());
            CollectionAssert.AreEqual(new[] { "menu" }, rig.Flow.Calls);
        }

        [Test]
        public void Quit_IsConfirmedThenCallsBack()
        {
            var rig = new Rig(GameState.MainMenu);
            rig.Controller.Run(n => n.Quit());
            Assert.AreEqual(0, rig.Quits);
            rig.Controller.Run(n => n.Confirm());
            Assert.AreEqual(1, rig.Quits);
        }

        [Test]
        public void WithoutFlow_ActionsReportAnError()
        {
            var state = new GameStateMachine(new EventBus(), GameState.MainMenu);
            var nav = new ShellNavigator(false);
            nav.OnGameState(GameState.MainMenu);
            var c = new ShellController(nav, state, null, null);
            Assert.IsFalse(c.FlowAvailable);
            Assert.IsNull(c.ContinueSlot);
            c.Run(n => n.NewGame(false));
            Assert.IsTrue(c.FlowError);
        }

        [Test]
        public void UiSources_NeverLoadSavesDirectly()
        {
            string root = FindRepoDir(Path.Combine("Assets", "_Project", "UI"));
            Assert.IsNotNull(root);
            var offenders = new List<string>();
            var direct = new Regex(@"\b\w*[Ss]ave\w*\s*\.\s*Load\s*\(", RegexOptions.Compiled);
            foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("~") || file.Contains(Path.DirectorySeparatorChar + "Tests" + Path.DirectorySeparatorChar)) continue;
                if (direct.IsMatch(File.ReadAllText(file))) offenders.Add(file);
            }
            CollectionAssert.IsEmpty(offenders, "UI must load saves only through ISessionFlow (R-10)");
        }

        static string FindRepoDir(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, relative);
                    if (Directory.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }
    }
}
