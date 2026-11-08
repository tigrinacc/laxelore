using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Net;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Jogo online (PROJETO): janelas originais de grupo (INTER_PARTY_QUICK_WINDOW), troca (INTER_TRADE_WINDOW),
    /// comunidade (INTER_COMMUNITY_WINDOW: amigos, grupo e clã) e o pedido de 2008 (INTER_HANDSHAKE_RESPONSE_WINDOW).
    /// Clique em outro jogador para o menu (cochichar, grupo, troca, duelo, amigo, clã). Chat: @texto = grupo,
    /// $texto = clã, /c nome texto = cochicho, !texto = todos os mapas; as abas Grupo e Clã também mandam no canal.
    /// </summary>
    public partial class Hud
    {
        OnlineClient Net => Game.I?.Net;
        bool IsOnline => Net != null && Net.Connected && Sim.NetRole == SimRole.Client;

        OrigView askView;
        Control askWin, partyQuick, tradeWin, commWin;
        PanelContainer playerMenu;
        OnlineClient.Ask askCur;
        float askT;
        int netRev = -1, chatSeen;
        int commTab;
        string commSel = "";
        LineEdit commName, tradeGold;
        VBoxContainer commList, clanBox;
        public bool TradeOpen => tradeWin != null && tradeWin.Visible;
        public bool CommunityOpen => commWin != null && commWin.Visible;

        void BuildOnline()
        {
            // pedido (grupo, troca, clã, duelo)
            askView = OrigView.Build("INTER_HANDSHAKE_RESPONSE_WINDOW");
            root.AddChild(askView);
            askWin = askView.N("INTER_HANDSHAKE_RESPONSE_WINDOW");
            if (askWin != null)
            {
                askWin.Visible = false;
                askView.OnPress("INTER_HANDSHAKE_RESPONSE_BUTTON", () => AnswerAsk(true));
                askView.OnPress("INTER_HANDSHAKE_RESPONSE_DENY_BUTTON", () => AnswerAsk(false));
                foreach (var b in new[] { "INTER_HANDSHAKE_RESPONSE_BUTTON", "INTER_HANDSHAKE_RESPONSE_DENY_BUTTON" })
                    foreach (var l in askView.All(b).SelectMany(x => x.GetChildren().OfType<Label>())) l.Text = b.EndsWith("DENY_BUTTON") ? "Recusar" : "Aceitar";
                foreach (var g in new[] { "INTER_HANDSHAKE_RESPONSE_AUTODENY_YELLOW_GAGE", "INTER_HANDSHAKE_RESPONSE_AUTODENY_ORANGE_GAGE", "INTER_HANDSHAKE_RESPONSE_AUTODENY_RED_GAGE" })
                    askView.Show(g, false);
            }

            // grupo: barras dos colegas à esquerda
            partyQuick = ui.N("INTER_PARTY_QUICK_WINDOW");

            // troca
            tradeWin = ui.N("INTER_TRADE_WINDOW");
            if (tradeWin != null)
            {
                ui.SetText("INTER_TRADE_TEXT", "Troca");
                ui.SetText("INTER_TRADE_MY_OK_TEXT", "Pronto");
                ui.SetText("INTER_TRADE_MY_CANCEL_TEXT", "Cancelar");
                ui.SetText("INTER_TRADE_USER_OK_TEXT", "Pronto");
                ui.Show("INTER_TRADE_USER_OK_BUTTON", false);
                ui.Show("INTER_TRADE_HELP_BUTTON", false);
                ui.OnPress("INTER_TRADE_EXIT_BUTTON", () => Net?.TradeCancel());
                ui.OnPress("INTER_TRADE_MY_CANCEL_BUTTON", () => Net?.TradeCancel());
                ui.OnPress("INTER_TRADE_MY_OK_BUTTON", TradeReady);
                for (int i = 0; i < 15; i++)
                {
                    int k = i;
                    if (ui.N<UiSlot>($"INTER_TRADE_MY_SLOT_{i:000}") is UiSlot s)
                    {
                        s.Accepts = d => d.StartsWith("inv:");
                        s.Dropped = d => { if (InvItem(d) is ItemDef it && Net?.Trade is var t && t != null && t.Mine.Count < 15) { var id = C.Inventory[int.Parse(d.Substring(4))]; if (OfferedCount(id) < C.Inventory.Count(x => x == id)) { t.Mine.Add(id); SendOffer(); } } };
                        s.RightClick += _ => { var t = Net?.Trade; if (t != null && k < t.Mine.Count) { t.Mine.RemoveAt(k); SendOffer(); } };
                    }
                }
                var money = ui.N("INTER_TRADE_MY_MONEY_TEXT");
                if (money != null)
                {
                    tradeGold = new LineEdit { Text = "0", Position = money.Position, Size = money.Size + new Vector2(0, 4), Alignment = HorizontalAlignment.Right, MaxLength = 10 };
                    tradeGold.AddThemeFontSizeOverride("font_size", 11);
                    tradeGold.TextSubmitted += _ => { SendOffer(); tradeGold.ReleaseFocus(); };
                    tradeGold.FocusExited += SendOffer;
                    money.GetParent().AddChild(tradeGold);
                    money.Visible = false;
                }
            }

            // comunidade
            commWin = ui.N("INTER_COMMUNITY_WINDOW");
            if (commWin != null)
            {
                ui.OnPress("INTER_COMM_EXIT_BUTTON", () => commWin.Visible = false);
                ui.Show("INTER_COMM_HELP_BUTTON", false);
                for (int i = 1; i <= 3; i++) { int k = i - 1; ui.OnPress($"INTER_COMM_TAB_0{i}", () => { commTab = k; commSel = ""; RefreshCommunity(); }); }
                ui.Show("INTER_COMM_FRIEND_TAB_BUTTON02", false);
                foreach (var n in new[] { "INTER_COMM_FRIEND_OPTION_BUTTON001", "INTER_COMM_FRIEND_OPTION_BUTTON002", "INTER_COMM_FRIEND_COMBOBOX01", "INTER_COMM_FRIEND_COMBOBOX02",
                                          "INTER_COMM_FRIEND_OPTION_TEXT002", "INTER_COMM_PARTY_COMBO_BUTTON", "INTER_PARTY_COMBOBOX", "INTER_COMM_PARTY_CHANGE_LEADER_BUTTON" })
                    ui.Show(n, false);
                ui.SetText("INTER_COMM_FRIEND_OPTION_TEXT001", "Nome:");
                ui.SetText("INTER_COMM_PARTY_OPTION_TEXT", "");
                ui.SetText("INTER_COMM_PARTY_KICK_TEXT", "Expulsar");
                if (ui.N("INTER_COMM_GROUP") is Control cg)
                {
                    commName = new LineEdit { Position = new Vector2(78, 14), Size = new Vector2(150, 18), PlaceholderText = "nome do jogador", MaxLength = 16 };
                    commName.AddThemeFontSizeOverride("font_size", 11);
                    cg.AddChild(commName);
                    commList = new VBoxContainer { Position = new Vector2(14, 86), Size = new Vector2(396, 296) };
                    commList.AddThemeConstantOverride("separation", 1);
                    cg.AddChild(commList);
                    clanBox = new VBoxContainer { Position = new Vector2(14, 404), Size = new Vector2(420, 28) };
                    var hb = new HBoxContainer();
                    hb.AddThemeConstantOverride("separation", 8);
                    hb.AddChild(UiKit.OrigButton("Criar clã", () => { var n = commName.Text.Trim(); if (n != "") Net?.ClanCreate(n); else Log("Escreva o nome do clã no campo Nome."); }, new Vector2(96, 22)));
                    hb.AddChild(UiKit.OrigButton("Convidar", () => { var n = TargetName(); if (n != "") Net?.ClanInvite(n); }, new Vector2(96, 22)));
                    hb.AddChild(UiKit.OrigButton("Sussurro", () => Whisper(TargetName()), new Vector2(96, 22)));
                    hb.AddChild(UiKit.OrigButton("Sair do clã", () => Msg.Confirm("Sair do clã?", () => Net?.ClanLeave()), new Vector2(96, 22)));
                    clanBox.AddChild(hb);
                    cg.AddChild(clanBox);
                }
                ui.OnPress("INTER_COMM_FRIEND_LIST01_WISPER_BUTTON", () => Whisper(TargetName()));
                ui.OnPress("INTER_COMM_FRIEND_LIST01_PARTY_BUTTON", () => { var n = TargetName(); if (n != "") Net?.PartyInvite(n); });
                ui.OnPress("INTER_COMM_FRIEND_LIST01_RESIST_BUTTON", () => { var n = TargetName(); if (n != "") Net?.FriendAdd(n); });
                ui.OnPress("INTER_COMM_FRIEND_LIST01_DELETE_BUTTON", () => { if (commSel != "") Net?.FriendDel(commSel); });
                ui.OnPress("INTER_COMM_PARTY_WHISPER_BUTTON", () => Whisper(TargetName()));
                ui.OnPress("INTER_COMM_PARTY_INVATE_BUTTON", () => { var n = TargetName(); if (n != "") Net?.PartyInvite(n); });
                ui.OnPress("INTER_COMM_PARTY_FRIEND_BUTTON", () => { var n = TargetName(); if (n != "") Net?.FriendAdd(n); });
                ui.OnPress("INTER_COMM_PARTY_OUT_BUTTON", () => Net?.PartyLeave());
                ui.OnPress("INTER_COMM_PARTY_KICK_BUTTON", () => { if (commSel != "") Net?.PartyKick(commSel); });
            }
        }

        string TargetName() => commSel != "" ? commSel : commName?.Text.Trim() ?? "";

        void Whisper(string name)
        {
            if (string.IsNullOrEmpty(name) || chatEdit == null) return;
            chatEdit.Text = $"/c {name} ";
            chatEdit.CaretColumn = chatEdit.Text.Length;
            chatEdit.GrabFocus();
        }

        public void TradeReady() { SendOffer(); Net?.TradeOk(); }

        int OfferedCount(string id) => Net?.Trade?.Mine.Count(x => x == id) ?? 0;

        void SendOffer()
        {
            var t = Net?.Trade;
            if (t == null) return;
            long.TryParse(tradeGold?.Text ?? "0", out long g);
            g = System.Math.Clamp(g, 0, C.Gold);
            if (tradeGold != null) tradeGold.Text = g.ToString();
            Net.TradeOffer(t.Mine, g);
        }

        public void ToggleCommunity()
        {
            if (commWin == null) return;
            if (!IsOnline) { Log("Comunidade: só no jogo online (escolha \"LaxeLore online\" na tela de servidor)."); return; }
            commWin.Visible = !commWin.Visible;
            if (commWin.Visible) { commWin.MoveToFront(); RefreshCommunity(); }
        }

        /// <summary>Chamado a cada quadro: chat que chegou, pedidos, janelas que mudaram.</summary>
        void TickOnline(float dt)
        {
            var net = Net;
            if (net == null || Sim.NetRole != SimRole.Client) return;
            net.Update(0);   // a WorldView já atualiza; aqui só garante as mensagens antes de desenhar
            for (; chatSeen < net.Chat.Count; chatSeen++)
            {
                var (ch, from, text) = net.Chat[chatSeen];
                switch (ch)
                {
                    case "sys": break;   // já veio como mensagem da simulação
                    case "party": AddChat($"[Grupo] {from}: {text}", "party", new Color(0.55f, 1f, 0.6f)); break;
                    case "clan": AddChat($"[Clã] {from}: {text}", "clan", new Color(1f, 0.75f, 0.45f)); break;
                    case "whisper": AddChat(from == C.Name ? $"[para] {text}" : $"[{from}] {text}", "whisper", new Color(0.95f, 0.6f, 1f)); break;
                    case "global": AddChat($"[Todos] {from}: {text}", "chat", new Color(0.7f, 0.95f, 1f)); break;
                    default:
                        AddChat($"{from}: {text}", "chat", Colors.White);
                        var who = from == C.Name ? Sim.Player : Sim.Entities.Values.OfType<PlayerEntity>().FirstOrDefault(p => p.Remote && p.Name == from);
                        if (who != null) W.Bubble(who.Id, text);
                        break;
                }
            }
            if (chatSeen > net.Chat.Count) chatSeen = net.Chat.Count;
            // pedido da vez
            if (askCur == null && net.Asks.Count > 0 && askWin != null)
            {
                askCur = net.Asks.Dequeue();
                if (!ShowDuelAsk(askCur))
                {
                    askView.SetText("INTER_HANDSHAKE_RESPONSE_TEXT", askCur.Text);
                    askView.SetText("INTER_HANDSHAKE_RESPONSE_WAITTIME_TEXT", "");
                    askWin.Visible = true;
                    askWin.MoveToFront();
                }
                askT = 15f;
                Sfx.I?.Ui("click", 1f);
            }
            if (askCur != null)
            {
                askT -= dt;
                if (askView.N<UiGauge>("INTER_HANDSHAKE_RESPONSE_AUTODENY_GREEN_GAGE") is UiGauge g) g.Value = askT / 15f;
                if (askT <= 0) AnswerAsk(false);
            }
            if (net.Rev != netRev)
            {
                netRev = net.Rev;
                RefreshPartyQuick();
                RefreshTrade();
                if (CommunityOpen) RefreshCommunity();
            }
            else if (partyQuick != null && partyQuick.Visible && (int)(t * 2) % 2 == 0) RefreshPartyQuick();
        }

        public void AnswerAsk(bool yes)
        {
            if (askCur == null) return;
            Net?.Answer(askCur, yes);
            askCur = null;
            if (askWin != null) askWin.Visible = false;
            if (pvpRespWin != null) pvpRespWin.Visible = false;
        }

        void RefreshPartyQuick()
        {
            if (partyQuick == null) return;
            var others = Net?.Party.Where(m => m.Name != C.Name).ToList() ?? new List<OnlineClient.Member>();
            partyQuick.Visible = others.Count > 0;
            for (int i = 0; i < 7; i++)
            {
                bool on = i < others.Count;
                ui.Show($"INTER_PARTY_QUICK_USER_{i:000}", on);
                if (!on) continue;
                var m = others[i];
                ui.SetText($"INTER_PARTY_QUICK_NAME_{i:000}", $"{m.Name} ({m.Level})");
                ui.SetText($"INTER_PARTY_QUICK_KEY_TEXT{i:000}", "");
                ui.Show($"INTER_PARTY_QUICK_LEADER_ICON_{i:000}", m.Name == Net.PartyLeader);
                if (ui.N<UiGauge>($"INTER_PARTY_QUICK_HP_GAGE{i:000}") is UiGauge hp) hp.Value = m.MaxHp > 0 ? m.Hp / m.MaxHp : 0;
                ui.Show($"INTER_PARTY_QUICK_MP_GAGE{i:000}", false);
            }
        }

        void RefreshTrade()
        {
            if (tradeWin == null) return;
            var t = Net?.Trade;
            bool open = t != null;
            if (open && !tradeWin.Visible) { tradeWin.Visible = true; InvWin.Visible = true; tradeWin.MoveToFront(); if (tradeGold != null) tradeGold.Text = "0"; RefreshInventory(); }
            if (!open) { if (tradeWin.Visible) tradeWin.Visible = false; return; }
            ui.SetText("INTER_TRADE_MY_NAME_TEXT", C.Name);
            ui.SetText("INTER_TRADE_USER_NAME_TEXT", t.With);
            ui.SetText("INTER_TRADE_USER_MONEY_TEXT", $"{t.TheirGold}");
            ui.SetText("INTER_TRADE_MY_WEIGHT_TEXT", t.MeOk ? "pronto" : "");
            ui.SetText("INTER_TRADE_USER_WEIGHT_TEXT", t.ThemOk ? "pronto" : "");
            ui.Show("INTER_TRADE_MY_OK_RECT", t.MeOk);
            ui.Show("INTER_TRADE_USER_OK_RECT", t.ThemOk);
            for (int i = 0; i < 15; i++)
            {
                if (ui.N<UiSlot>($"INTER_TRADE_MY_SLOT_{i:000}") is UiSlot s)
                {
                    var it = i < t.Mine.Count ? Db.Item(t.Mine[i]) : null;
                    s.Icon = UiKit.ItemIcon(it); s.TooltipText = it != null ? UiKit.ItemTooltip(it, t.Mine[i]) + UiKit.Hint("(botão direito: tirar)") : "Arraste itens do inventário"; s.QueueRedraw();
                }
                if (ui.N<UiSlot>($"INTER_TRADE_USER_SLOT_{i:000}") is UiSlot u)
                {
                    var it = i < t.Theirs.Count ? Db.Item(t.Theirs[i]) : null;
                    u.Icon = UiKit.ItemIcon(it); u.TooltipText = it != null ? UiKit.ItemTooltip(it, t.Theirs[i]) : ""; u.QueueRedraw();
                }
            }
        }

        void RefreshCommunity()
        {
            if (commWin == null || commList == null) return;
            var net = Net;
            for (int i = 1; i <= 3; i++)
                if (ui.N<BaseButton>($"INTER_COMM_TAB_0{i}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(i - 1 == commTab); b.QueueRedraw(); }
            ui.Show("INTER_COMM_FRIEND_GROUP", commTab == 0);
            ui.Show("INTER_COMM_PARTY_GROUP", commTab == 1);
            ui.Show("INTER_COMM_PARTY_LEADER_GROUP", commTab == 1 && net?.PartyLeader == C.Name);
            ui.Show("INTER_COMM_CLAN_GROUP", commTab == 2);
            if (clanBox != null) clanBox.Visible = commTab == 2;
            commName.Visible = true;
            foreach (var c in commList.GetChildren()) c.QueueFree();
            List<OnlineClient.Member> rows;
            string head;
            if (commTab == 0) { rows = net?.Friends ?? new List<OnlineClient.Member>(); head = $"Amigos ({rows.Count(r => r.Online)} online)"; }
            else if (commTab == 1) { rows = net?.Party ?? new List<OnlineClient.Member>(); head = rows.Count > 0 ? $"Grupo de {net.PartyLeader} ({rows.Count}/6)" : "Sem grupo. Convide alguém (nome + Convite) ou clique em um jogador."; }
            else { rows = net?.Clan ?? new List<OnlineClient.Member>(); head = net?.ClanName != "" ? $"Clã {net.ClanName} — líder {net.ClanLeader} ({rows.Count} membros)" : "Sem clã. Escreva um nome e clique em Criar clã."; }
            commList.AddChild(UiKit.Text(head, 12, UiKit.Gold));
            foreach (var r in rows)
            {
                string mapTxt = r.MapName != "" ? r.MapName : Db.Maps.TryGetValue(r.Map, out var md) ? md.Name : "";
                string line = commTab == 1 ? $"{r.Name}  nível {r.Level}  HP {r.Hp:0}/{r.MaxHp:0}  {mapTxt}{(r.Name == net.PartyLeader ? "  (líder)" : "")}"
                            : $"{r.Name}  {(r.Online ? $"online — nível {r.Level}, {mapTxt}" : "offline")}";
                var b = new Button { Text = line, Flat = true, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(390, 20) };
                b.AddThemeFontSizeOverride("font_size", 12);
                b.AddThemeColorOverride("font_color", r.Name == commSel ? new Color(1, 0.85f, 0.4f) : r.Online || commTab == 1 ? Colors.White : new Color(0.6f, 0.6f, 0.6f));
                var name = r.Name;
                b.Pressed += () => { commSel = commSel == name ? "" : name; RefreshCommunity(); };
                commList.AddChild(b);
            }
        }

        // ---------------------------------------------------------------- menu do jogador (clique em outro jogador)
        public void ShowPlayerMenu(PlayerEntity rp)
        {
            if (!IsOnline || rp == null) return;
            if (Sim.CanPvp(rp)) { Sim.CmdAttack(rp.Id); return; }
            playerMenu?.QueueFree();
            var mp = root.GetViewport().GetMousePosition();
            playerMenu = UiKit.Window(root, $"{rp.Name} (nível {rp.C.Level}){(rp.Clan != "" ? $" — {rp.Clan}" : "")}", mp + new Vector2(12, 0), 200, null);
            var v = UiKit.Body(playerMenu);
            void Opt(string text, System.Action a) => v.AddChild(UiKit.OrigButton(text, () => { a(); playerMenu.Visible = false; }, new Vector2(190, 24)));
            Opt("Cochichar", () => Whisper(rp.Name));
            Opt("Convidar para o grupo", () => Net.PartyInvite(rp.Name));
            Opt("Trocar itens", () => Net.TradeRequest(rp.Name));
            Opt("Desafiar para duelo", () => OpenDuelRequest(rp.Name));
            Opt("Adicionar amigo", () => Net.FriendAdd(rp.Name));
            if (Net.ClanName != "" && Net.ClanLeader == C.Name && rp.Clan == "") Opt("Convidar para o clã", () => Net.ClanInvite(rp.Name));
            playerMenu.Visible = true;
            playerMenu.MoveToFront();
        }

        /// <summary>Chat online: devolve true se a mensagem foi para o servidor.</summary>
        bool SendChatOnline(string text)
        {
            if (!IsOnline) return false;
            if (text.StartsWith("/c ") || text.StartsWith("/w "))
            {
                var parts = text.Substring(3).Trim().Split(' ', 2);
                if (parts.Length < 2 || parts[1].Trim() == "") { Log("Cochicho: /c nome mensagem"); return true; }
                Net.Say("whisper", parts[1], parts[0]);
                return true;
            }
            if (text.StartsWith("/")) return false;   // comandos de GM continuam locais
            if (text.StartsWith("@")) { Net.Say("party", text.Substring(1)); return true; }
            if (text.StartsWith("$")) { Net.Say("clan", text.Substring(1)); return true; }
            if (text.StartsWith("!")) { Net.Say("global", text.Substring(1)); return true; }
            Net.Say(chatTab == 3 ? "party" : chatTab == 4 ? "clan" : "all", text);
            return true;
        }
    }
}
