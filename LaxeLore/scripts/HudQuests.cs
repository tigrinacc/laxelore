using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Quests: diário (janela original INTER_QUEST_WINDOW, tecla L), quadro de quests do NPC (INTER_NPC_QUEST_WINDOW),
    /// conversa da quest na faixa de diálogo do NPC e o rastreador no canto da tela.
    /// </summary>
    public partial class Hud
    {
        public Control QuestWin, NpcQuestWin;
        RichTextLabel npcRich, questPage;
        ItemList questList;
        VBoxContainer npcQuestBox;
        VBoxContainer tracker;
        readonly List<int> questIds = new List<int>();
        int questTab;
        int questSel;
        bool noAutoQuest;

        static readonly Color QYellow = new Color(1f, 0.85f, 0.35f), QGrey = new Color(0.7f, 0.7f, 0.7f);

        /// <summary>Texto do cliente (com &lt;BR&gt;, &lt;USERNAME&gt; e cores &lt;C0xAARRGGBB&gt;) para BBCode.</summary>
        public string QuestBb(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "0") return "";
            s = s.Replace("[", "[lb]");
            s = Regex.Replace(s, "<br>", "\n", RegexOptions.IgnoreCase);
            s = s.Replace("(Q)", "(L)");   // aqui o diário de quests abre no L (o Q gira a câmera)
            s = Regex.Replace(s, "<username>", C.Name, RegexOptions.IgnoreCase);
            s = Regex.Replace(s, "<class>", ClassName(C.ClassId), RegexOptions.IgnoreCase);
            s = Regex.Replace(s, "<C0x[0-9a-fA-F]{2}([0-9a-fA-F]{6})>", "[color=#$1]");
            s = s.Replace("</C>", "[/color]");
            // marcas abertas sem fechar (erros do próprio texto original)
            int open = Regex.Matches(s, @"\[color=").Count, close = Regex.Matches(s, @"\[/color\]").Count;
            for (int i = close; i < open; i++) s += "[/color]";
            return s.Trim();
        }

        void BuildQuests()
        {
            QuestWin = ui.N("INTER_QUEST_WINDOW");
            NpcQuestWin = ui.N("INTER_NPC_QUEST_WINDOW");
            if (QuestWin != null)
            {
                QuestWin.Visible = false;
                ui.SetText("INTER_QUEST_TEXT", "Quests");
                foreach (var n in new[] { "INTER_QUEST_SUBJECT", "INTER_QUEST_DESC", "INTER_QUEST_CONDITION", "INTER_QUEST_REWARD_TITLE", "INTER_QUEST_REWARD", "INTER_QUEST_REWARD_ITEM", "INTER_QUEST_HELP_BUTTON" })
                    ui.Show(n, false);
                string[] tabs = { "Em andamento", "Concluídas", "Disponíveis" };
                for (int i = 0; i < 3; i++)
                {
                    int k = i;
                    if (ui.N<BaseButton>($"INTER_QUEST_TAB_0{i + 1}") is BaseButton b)
                    {
                        var own = b.FindChildren("*", "Label", true, false).OfType<Label>().ToList();
                        if (own.Count > 0) { own[0].Text = tabs[i]; foreach (var extra in own.Skip(1)) extra.Visible = false; }
                        else AddCenteredLabel(b, tabs[i]);
                        b.Pressed += () => { questTab = k; questSel = 0; RefreshQuests(); };
                    }
                    foreach (var n in new[] { "SCROLL_BAR", "LIST_UP_BUTTON", "LIST_DOWN_BUTTON", "INFO_SCROLL_BAR", "INFO_UP_BUTTON", "INFO_DOWN_BUTTON" })
                        ui.Show($"INTER_QUEST_{n}_0{i + 1}", false);
                    if (i > 0) ui.Show($"INTER_QUEST_GROUP_0{i + 1}", false);
                }
                var listHost = ui.N("INTER_QUEST_LIST_CONTROL_01");
                questList = new ItemList { Size = new Vector2(listHost.Size.X + 16, listHost.Size.Y), SameColumnWidth = true, AllowReselect = true };
                questList.AddThemeFontOverride("font", OrigView.UiFont);
                questList.AddThemeFontSizeOverride("font_size", 12);
                questList.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
                questList.ItemSelected += i => { questSel = (int)i; RefreshQuestPage(); };
                listHost.AddChild(questList);
                var pageHost = ui.N("INTER_QUEST_SCROLL_PAGE_01");
                questPage = new RichTextLabel { Size = new Vector2(pageHost.Size.X + 16, pageHost.Size.Y), BbcodeEnabled = true, ScrollActive = true, SelectionEnabled = false };
                questPage.AddThemeFontOverride("normal_font", OrigView.UiFont);
                questPage.AddThemeFontSizeOverride("normal_font_size", 12);
                pageHost.AddChild(questPage);
                ui.SetText("INTER_QUEST_GIVE_UP_TEXT", "Desistir");
                ui.SetText("INTER_QUEST_CLOSE_TEXT", "Fechar");
                ui.OnPress("INTER_QUEST_GIVE_UP", () =>
                {
                    if (questTab != 0 || questSel >= questIds.Count) return;
                    int qid = questIds[questSel];
                    Msg.Confirm($"Desistir de \"{Db.Quests[qid].Title}\"? (os itens que a quest deu saem do inventário)", () => { Sim.CmdQuestAbandon(qid); RefreshQuests(); });
                });
                ui.OnPress("INTER_QUEST_CLOSE", () => QuestWin.Visible = false);
                ui.OnPress("INTER_QUEST_EXIT_BUTTON", () => QuestWin.Visible = false);
            }
            if (NpcQuestWin != null)
            {
                NpcQuestWin.Visible = false;
                ui.SetText("INTER_NPC_QUEST_TITLE_TEXT", "Quests");
                ui.Show("INTER_NPC_QUEST_STORE_BUTTON", false);
                npcQuestBox = new VBoxContainer { Position = new Vector2(12, 32), Size = new Vector2(196, 100) };
                npcQuestBox.AddThemeConstantOverride("separation", 2);
                NpcQuestWin.AddChild(npcQuestBox);
            }
            // texto longo da quest na faixa de diálogo do NPC
            var sg = ui.N("INTER_NPCMODE_SPEECH_GROUP");
            npcRich = new RichTextLabel { Position = new Vector2(8, 2), Size = new Vector2(990, 114), BbcodeEnabled = true, ScrollActive = true, Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
            npcRich.AddThemeFontOverride("normal_font", OrigView.UiFont);
            npcRich.AddThemeFontSizeOverride("normal_font_size", 14);
            npcRich.AddThemeColorOverride("default_color", new Color(0.95f, 0.93f, 0.85f));
            (sg ?? NpcWin).AddChild(npcRich);
            // rastreador
            tracker = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            tracker.AddThemeConstantOverride("separation", 1);
            root.AddChild(tracker);
            root.MoveChild(tracker, 0);   // atrás das janelas
        }

        public void ToggleQuests()
        {
            if (QuestWin == null) return;
            QuestWin.Visible = !QuestWin.Visible;
            if (QuestWin.Visible) { QuestWin.MoveToFront(); RefreshQuests(); }
        }

        IEnumerable<QuestDef> QuestsOfTab(int tab)
        {
            switch (tab)
            {
                case 0: return C.QuestActive.Keys.Where(Db.Quests.ContainsKey).Select(k => Db.Quests[k]);
                case 1: return C.QuestDone.Where(Db.Quests.ContainsKey).Select(k => Db.Quests[k]);
                default: return Db.Quests.Values.Where(q => Sim.StateOf(q.Id) == Simulation.QuestState.Available);
            }
        }

        public void RefreshQuests()
        {
            RefreshTracker();
            if (QuestWin == null || !QuestWin.Visible) return;
            questIds.Clear();
            questList.Clear();
            foreach (var q in QuestsOfTab(questTab).OrderBy(q => q.Id))
            {
                questIds.Add(q.Id);
                var st = Sim.StateOf(q.Id);
                string mark = st == Simulation.QuestState.Ready ? "[pronta] " : "";
                questList.AddItem(mark + q.Title);
                questList.SetItemCustomFgColor(questList.ItemCount - 1, st == Simulation.QuestState.Ready ? QYellow : new Color(0.9f, 0.9f, 0.9f));
            }
            questSel = Mathf.Clamp(questSel, 0, Mathf.Max(0, questIds.Count - 1));
            if (questIds.Count > 0) questList.Select(questSel);
            RefreshQuestPage();
        }

        void RefreshQuestPage()
        {
            if (questPage == null) return;
            if (questSel >= questIds.Count) { questPage.Text = questTab == 0 ? "Nenhuma quest em andamento.\nFale com os NPCs: quem tem quest mostra um [color=#ffd95a]![/color] em cima da cabeça." : ""; return; }
            var q = Db.Quests[questIds[questSel]];
            var sb = new System.Text.StringBuilder();
            sb.Append($"[color=#ffd95a][b]{q.Title}[/b][/color]\n");
            sb.Append($"[color=#9efcf9]{QuestBb(q.Objective)}[/color]\n");
            int gm = Sim.NpcMap(q.Giver), em = Sim.NpcMap(q.End);
            sb.Append($"Quem dá: {Sim.NpcName(q.Giver)}{(gm != 0 && Db.Maps.TryGetValue(gm, out var g) ? $" ({g.Name})" : "")}");
            if (q.End != q.Giver) sb.Append($"  ·  Entregar a: {Sim.NpcName(q.End)}{(em != 0 && Db.Maps.TryGetValue(em, out var e) ? $" ({e.Name})" : "")}");
            sb.Append('\n');
            if (q.MinLevel > 0) sb.Append($"Nível mínimo: {q.MinLevel}\n");
            if (questTab == 0)
                foreach (var line in Sim.QuestProgress(q)) sb.Append($"  • {line}\n");
            sb.Append($"[color=#c8c0a8]{RewardText(q)}[/color]\n\n");
            sb.Append(QuestBb(questTab == 1 ? q.Done : q.Intro));
            questPage.Text = sb.ToString();
            questPage.ScrollToLine(0);
        }

        string RewardText(QuestDef q)
        {
            var parts = new List<string>();
            if (q.RewardExp > 0) parts.Add($"{q.RewardExp} EXP");
            if (q.RewardGold > 0) parts.Add($"{q.RewardGold} ouro");
            foreach (var it in q.RewardItems) parts.Add($"{Db.Item(it[0].ToString())?.Name}{(it[1] > 1 ? $" ×{it[1]}" : "")}");
            if (q.RewardChoice.Count > 0) parts.Add("à escolha: " + string.Join(" ou ", q.RewardChoice.Select(c => Db.Item(c[0].ToString())?.Name)));
            if (q.ClassItems.Count > 0) parts.Add("arma da sua classe");
            if (q.Promote) parts.Add("evolução de classe");
            return parts.Count > 0 ? "Recompensa: " + string.Join(", ", parts) : "";
        }

        // ---------------------------------------------------------------- rastreador
        public void RefreshTracker()
        {
            if (tracker == null || Sim?.Player == null) return;
            foreach (var c in tracker.GetChildren()) c.QueueFree();
            var vs = root.GetViewportRect().Size;
            tracker.Position = new Vector2(vs.X - 262, 214);
            tracker.Size = new Vector2(250, 10);
            foreach (var qid in C.QuestActive.Keys.OrderBy(k => k).Take(5))
            {
                if (!Db.Quests.TryGetValue(qid, out var q)) continue;
                bool ready = Sim.StateOf(qid) == Simulation.QuestState.Ready;
                tracker.AddChild(TrackerLine(q.Title, 13, ready ? QYellow : new Color(1f, 0.93f, 0.75f)));
                foreach (var line in Sim.QuestProgress(q).Take(4))
                    tracker.AddChild(TrackerLine("  " + line, 11, new Color(0.88f, 0.88f, 0.88f)));
            }
        }

        static Label TrackerLine(string text, int size, Color col)
        {
            var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(250, 0) };
            l.AddThemeFontOverride("font", OrigView.UiFont);
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", col);
            l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            l.AddThemeConstantOverride("outline_size", 4);
            return l;
        }

        // ---------------------------------------------------------------- conversa com o NPC
        /// <summary>Quadro das quests do NPC. Devolve true se abriu direto uma quest pronta para entregar.</summary>
        bool ShowNpcQuests(NpcEntity n)
        {
            if (NpcQuestWin == null) return false;
            foreach (var c in npcQuestBox.GetChildren()) c.QueueFree();
            var list = Sim.QuestsAt(n.Def.Id);
            NpcQuestWin.Visible = list.Count > 0;
            if (list.Count == 0) return false;
            // o quadro fica por cima das faixas pretas da conversa (que são de outra árvore da interface)
            for (Node c = NpcQuestWin; c != null && c != this; c = c.GetParent()) if (c is CanvasItem ci) ci.MoveToFront();
            foreach (var img in NpcWin.GetChildren().OfType<Control>().Where(x => x.Name.ToString().StartsWith("INTER_NEW_IMAGE"))) img.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (var (q, st) in list.Take(6))
            {
                string mark = st == Simulation.QuestState.Available ? "!" : st == Simulation.QuestState.Ready ? "?" : "…";
                var b = new Button { Text = $"{mark}  {q.Title}", Flat = true, Alignment = HorizontalAlignment.Left, ClipText = true, CustomMinimumSize = new Vector2(196, 16) };
                b.AddThemeFontOverride("font", OrigView.UiFont);
                b.AddThemeFontSizeOverride("font_size", 12);
                b.AddThemeColorOverride("font_color", st == Simulation.QuestState.Active ? QGrey : QYellow);
                b.AddThemeColorOverride("font_hover_color", Colors.White);
                var qq = q;
                b.Pressed += () => ShowQuestTalk(n, qq);
                npcQuestBox.AddChild(b);
            }
            var ready = list.FirstOrDefault(x => x.st == Simulation.QuestState.Ready && x.q.End == n.Def.Id);
            bool auto = !noAutoQuest;
            noAutoQuest = false;
            if (auto && ready.q != null) { ShowQuestTalk(n, ready.q); return true; }
            return false;
        }

        void SetNpcText(string bb)
        {
            bool rich = !string.IsNullOrEmpty(bb);
            npcRich.Visible = rich;
            ui.Show("INTER_NPC_SPEECH_MAIN_TEXT01", !rich);
            ui.Show("INTER_NPC_SPEECH_MAIN_TEXT02", !rich);
            if (rich) { npcRich.Text = bb; npcRich.ScrollToLine(0); }
        }

        public void ShowQuestTalk(NpcEntity n, QuestDef q)
        {
            var st = Sim.StateOf(q.Id);
            foreach (var c in npcButtons.GetChildren()) c.QueueFree();
            string head = $"[color=#ffd95a][b]{q.Title}[/b][/color]\n";
            switch (st)
            {
                case Simulation.QuestState.Available:
                    SetNpcText(head + QuestBb(q.Intro) + $"\n[color=#c8c0a8]{RewardText(q)}[/color]");
                    npcButtons.AddChild(NpcOption("Aceitar", () =>
                    {
                        var why = Sim.CmdQuestAccept(q.Id);
                        if (why != "") Log(why);
                        RefreshQuests();
                        ShowNpc(n);
                    }));
                    npcButtons.AddChild(NpcOption("Recusar", () => { noAutoQuest = true; ShowNpc(n); }));
                    break;
                case Simulation.QuestState.Ready when q.End == n.Def.Id:
                    SetNpcText(head + QuestBb(q.Done) + $"\n[color=#c8c0a8]{RewardText(q)}[/color]");
                    if (q.RewardChoice.Count > 0)
                        for (int i = 0; i < q.RewardChoice.Count; i++)
                        {
                            int k = i;
                            var it = Db.Item(q.RewardChoice[i][0].ToString());
                            var b = NpcOption(it?.Name ?? "?", () => Complete(n, q, k));
                            b.CustomMinimumSize = new Vector2(170, 26);
                            b.TooltipText = it != null ? RichTip.Plain(UiKit.ItemTooltip(it)) : "";
                            npcButtons.AddChild(b);
                        }
                    else npcButtons.AddChild(NpcOption("Concluir", () => Complete(n, q, 0)));
                    npcButtons.AddChild(NpcOption("Voltar", () => { noAutoQuest = true; ShowNpc(n); }));
                    break;
                default:
                    // em andamento: quem deu lembra o que falta; quem recebe avisa que o item sumiu
                    bool atEnd = q.End == n.Def.Id && q.End != q.Giver;
                    string txt = atEnd && q.Missing != "" ? q.Missing : q.Reminder != "" ? q.Reminder : q.Objective;
                    var prog = string.Join("\n", Sim.QuestProgress(q).Select(l => "• " + l));
                    SetNpcText(head + QuestBb(txt) + (prog != "" ? $"\n[color=#9efcf9]{prog}[/color]" : ""));
                    npcButtons.AddChild(NpcOption("Desistir", () => Msg.Confirm($"Desistir de \"{q.Title}\"?", () => { Sim.CmdQuestAbandon(q.Id); RefreshQuests(); ShowNpc(n); })));
                    npcButtons.AddChild(NpcOption("Voltar", () => { noAutoQuest = true; ShowNpc(n); }));
                    break;
            }
        }

        void Complete(NpcEntity n, QuestDef q, int choice)
        {
            var why = Sim.CmdQuestComplete(q.Id, choice);
            if (why != "") { Log(why); return; }
            RefreshInfo();
            RefreshQuests();
            ShowNpc(n);
        }
    }
}
