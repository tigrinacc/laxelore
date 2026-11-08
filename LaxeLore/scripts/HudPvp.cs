using System.Linq;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Janelas de PvP de 2008 (core: SimulationPvp, servidor: server/Server.cs DuelMatch):
    /// · INTER_PVP_REQUEST_WINDOW: desafiar com tempo (3 min / sem limite), modo (normal, aposta de ouro, treino) e
    ///   vitória (1 rodada / melhor de 3).
    /// · INTER_PVP_RESPONSE_WITH_PIECE_WINDOW: quem é desafiado vê as regras e aceita ou recusa (15 s).
    /// · INTER_PVP_TIME_WINDOW: tempo que falta e placar durante o duelo (botão Desistir).
    /// · INTER_PKPOINTBAR_WINDOW: barra dos pontos PK; INTER_PK_POINT_ITEM_WINDOW: o que saiu do Orbe da Vida.
    /// </summary>
    public partial class Hud
    {
        OrigView pvpReqView, pvpRespView, pvpTimeView, pkBarView, pkItemView;
        Control pvpReqWin, pvpRespWin, pvpTimeWin, pkBarWin, pkItemWin;
        string pvpTarget = "";
        readonly Simulation.DuelRules pvpRules = new Simulation.DuelRules();
        LineEdit pvpBet;
        Label pvpScore;
        int lifeOrbSeen;

        void BuildPvp()
        {
            pvpReqView = OrigView.Build("INTER_PVP_REQUEST_WINDOW");
            root.AddChild(pvpReqView);
            pvpReqWin = pvpReqView.N("INTER_PVP_REQUEST_WINDOW");
            if (pvpReqWin != null)
            {
                pvpReqWin.Visible = false;
                pvpReqView.SetText("PVP_REQUEST_MAIN_TEXT001", "Tempo");
                pvpReqView.SetText("PVP_REQUEST_MAIN_TEXT002", "Modo");
                pvpReqView.SetText("PVP_REQUEST_MAIN_TEXT003", "Vitória");
                // os títulos vêm com largura 0 no original (quebravam letra por letra) e alguns botões vêm escondidos
                foreach (var n in new[] { "PVP_REQUEST_MAIN_TEXT001", "PVP_REQUEST_MAIN_TEXT002", "PVP_REQUEST_MAIN_TEXT003" })
                    foreach (var l in pvpReqView.All(n).OfType<Label>()) { l.AutowrapMode = TextServer.AutowrapMode.Off; l.Size = new Vector2(200, 18); }
                foreach (var n in new[] { "INTER_PVP_REQUEST_TIMEMODE_THREEMIN_BUTTON", "INTER_PVP_REQUEST_TIMEMODE_INFINITE_BUTTON", "INTER_PVP_REQUEST_BATTLEMODE_PIECE_BUTTON",
                                          "INTER_PVP_REQUEST_BATTLEMODE_NORMAL_BUTTON", "INTER_PVP_REQUEST_BATTLEMODE_TEST_BUTTON", "INTER_PVP_REQUEST_WINMODE_ONE_BUTTON",
                                          "INTER_PVP_REQUEST_WINMODE_THREE_BUTTON", "INTER_PVP_REQUEST_PIECE_EDITBOX" })
                    pvpReqView.Show(n, true);
                foreach (var l in pvpReqView.All("INTER_PVP_REQUEST_WINMODE_THREE_BUTTON").SelectMany(b => b.FindChildren("*", "Label", true, false).OfType<Label>()))
                { l.Text = "Melhor de 3"; l.Visible = true; l.AutowrapMode = TextServer.AutowrapMode.Off; l.Size = new Vector2(90, 18); }
                foreach (var (n, t) in new[] { ("PVP_REQUEST_TEXT", "3 minutos"), ("PVP_REQUEST_TEXT001", "Sem limite"), ("PVP_REQUEST_TEXT002", "Aposta (ouro)"),
                                                ("PVP_REQUEST_TEXT003", "Normal"), ("PVP_REQUEST_TEXT004", "Treino"), ("PVP_REQUEST_TEXT005", "1 rodada"),
                                                ("PVP_REQUEST_TEXT006", "Melhor de 3"), ("PVP_REQUEST_TEXT007", "Desafiar"), ("PVP_REQUEST_TEXT008", "Cancelar") })
                    pvpReqView.SetText(n, t);
                pvpReqView.OnPress("INTER_PVP_REQUEST_TIMEMODE_THREEMIN_BUTTON", () => { pvpRules.Time = 180; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_TIMEMODE_INFINITE_BUTTON", () => { pvpRules.Time = 0; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_BATTLEMODE_NORMAL_BUTTON", () => { pvpRules.Mode = "normal"; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_BATTLEMODE_PIECE_BUTTON", () => { pvpRules.Mode = "bet"; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_BATTLEMODE_TEST_BUTTON", () => { pvpRules.Mode = "test"; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_WINMODE_ONE_BUTTON", () => { pvpRules.Wins = 1; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_WINMODE_THREE_BUTTON", () => { pvpRules.Wins = 2; RefreshPvpRequest(); });
                pvpReqView.OnPress("INTER_PVP_REQUEST_DENY_BUTTON", () => pvpReqWin.Visible = false);
                pvpReqView.OnPress("INTER_PVP_REQUEST_SEND_BUTTON", SendDuel);
                pvpBet = pvpReqView.N<LineEdit>("INTER_PVP_REQUEST_PIECE_EDITBOX");
                if (pvpBet != null) { pvpBet.Text = "1000"; pvpBet.PlaceholderText = "ouro"; }
                Place(pvpReqWin, false);
            }

            pvpRespView = OrigView.Build("INTER_PVP_RESPONSE_WITH_PIECE_WINDOW");
            root.AddChild(pvpRespView);
            pvpRespWin = pvpRespView.N("INTER_PVP_RESPONSE_WITH_PIECE_WINDOW");
            if (pvpRespWin != null)
            {
                pvpRespWin.Visible = false;
                pvpRespView.SetText("PVP_RESPONSE_ACCEPT_EC_PIECE_TEXT001", "Aceitar");
                pvpRespView.SetText("PVP_RESPONSE_DENY_EC_PIECE_TEXT001", "Recusar");
                pvpRespView.OnPress("INTER_PVP_RES_WP_ACCEPT_BUTTON", () => AnswerAsk(true));
                pvpRespView.OnPress("INTER_PVP_RES_WP_DENY_BUTTON", () => AnswerAsk(false));
                foreach (var g in new[] { "INTER_HANDSHAKE_RESPONSE_AUTODENY_YELLOW_GAGE002", "INTER_HANDSHAKE_RESPONSE_AUTODENY_ORANGE_GAGE002", "INTER_HANDSHAKE_RESPONSE_AUTODENY_RED_GAGE002" })
                    pvpRespView.Show(g, false);
                Place(pvpRespWin, false);
            }

            pvpTimeView = OrigView.Build("INTER_PVP_TIME_WINDOW");
            root.AddChild(pvpTimeView);
            pvpTimeWin = pvpTimeView.N("INTER_PVP_TIME_WINDOW");
            if (pvpTimeWin != null)
            {
                pvpTimeWin.Visible = false;
                pvpScore = UiKit.Text("", 12, UiKit.Gold);
                pvpScore.Position = new Vector2(8, 42);
                pvpTimeWin.AddChild(pvpScore);
                var give = UiKit.OrigButton("Desistir", () => Net?.DuelGiveUp(), new Vector2(80, 22));
                give.Position = new Vector2(pvpTimeWin.Size.X - 84, 40);
                pvpTimeWin.AddChild(give);
                Place(pvpTimeWin, false);
            }

            pkBarView = OrigView.Build("INTER_PKPOINTBAR_WINDOW");
            root.AddChild(pkBarView);
            pkBarWin = pkBarView.N("INTER_PKPOINTBAR_WINDOW");
            if (pkBarWin != null) { pkBarWin.Visible = false; pkBarWin.MouseFilter = Control.MouseFilterEnum.Pass; Place(pkBarWin, true); }

            pkItemView = OrigView.Build("INTER_PK_POINT_ITEM_WINDOW");
            root.AddChild(pkItemView);
            pkItemWin = pkItemView.N("INTER_PK_POINT_ITEM_WINDOW");
            if (pkItemWin != null)
            {
                pkItemWin.Visible = false;
                foreach (var l in pkItemView.All("INTER_PK_BEAD_ITEM_CHECK_BUTTON").SelectMany(b => b.GetChildren().OfType<Label>())) l.Text = "OK";
                pkItemView.OnPress("INTER_PK_BEAD_ITEM_CHECK_BUTTON", () => pkItemWin.Visible = false);
                Place(pkItemWin, false);
            }
        }

        /// <summary>Menu do jogador → "Desafiar para duelo": abre a janela com as regras.</summary>
        public void OpenDuelRequest(string name)
        {
            pvpTarget = name;
            if (pvpReqWin == null) { Net?.DuelRequest(name); return; }
            pvpReqView.SetText("PVP_REQUEST_MAIN_TEXT", $"Duelo contra {name}");
            pvpReqWin.Visible = true; pvpReqWin.MoveToFront();
            RefreshPvpRequest();
        }

        void RefreshPvpRequest()
        {
            void Mark(string n, bool on) { foreach (var b in pvpReqView.All(n).OfType<UiButton>()) { b.ToggleMode = true; b.SetPressedNoSignal(on); } }
            Mark("INTER_PVP_REQUEST_TIMEMODE_THREEMIN_BUTTON", pvpRules.Time > 0);
            Mark("INTER_PVP_REQUEST_TIMEMODE_INFINITE_BUTTON", pvpRules.Time == 0);
            Mark("INTER_PVP_REQUEST_BATTLEMODE_NORMAL_BUTTON", pvpRules.Mode == "normal");
            Mark("INTER_PVP_REQUEST_BATTLEMODE_PIECE_BUTTON", pvpRules.Mode == "bet");
            Mark("INTER_PVP_REQUEST_BATTLEMODE_TEST_BUTTON", pvpRules.Mode == "test");
            Mark("INTER_PVP_REQUEST_WINMODE_ONE_BUTTON", pvpRules.Wins == 1);
            Mark("INTER_PVP_REQUEST_WINMODE_THREE_BUTTON", pvpRules.Wins == 2);
            if (pvpBet != null) pvpBet.Editable = pvpRules.Mode == "bet";
        }

        void SendDuel()
        {
            var r = new Simulation.DuelRules { Time = pvpRules.Time, Wins = pvpRules.Wins, Mode = pvpRules.Mode };
            if (r.Mode == "bet")
            {
                long.TryParse(pvpBet?.Text?.Replace(".", "").Trim() ?? "0", out r.Bet);
                if (r.Bet <= 0) { Log("Diga quanto ouro vale a aposta."); return; }
                if (r.Bet > C.Gold) { Log("Você não tem esse ouro para apostar."); return; }
            }
            Net?.DuelRequest(pvpTarget, r);
            pvpReqWin.Visible = false;
        }

        /// <summary>Pedido de duelo: mostra as regras na janela de resposta de 2008 (em vez do pedido comum).</summary>
        public bool ShowDuelAsk(LaxeLore.Core.Net.OnlineClient.Ask a)
        {
            if (pvpRespWin == null || a.Kind != "duel" || a.Rules == null) return false;
            var r = a.Rules;
            pvpRespView.SetText("PVP_RES_WP_MAIN_TEXT", $"{a.From} desafiou você para um duelo.");
            pvpRespView.SetText("PVP_RES_WP_WARNING_TEXT", r.Mode == "bet" ? (r.Bet > C.Gold ? "Você não tem o ouro da aposta!" : $"Quem perder paga {r.Bet:N0} de ouro.") : r.Mode == "test" ? "Treino: não conta vitória nem derrota." : "");
            pvpRespView.SetText("PVP_RESPONSE_TIME_TEXT001", r.Time > 0 ? "3 minutos" : "Sem limite");
            pvpRespView.SetText("PVP_RESPONSE_BATTLEMODE_TEXT001", r.Mode == "bet" ? "Aposta" : r.Mode == "test" ? "Treino" : "Normal");
            pvpRespView.SetText("PVP_RESPONSE_WINMODE_TEXT001", r.Wins > 1 ? "Melhor de 3" : "1 rodada");
            pvpRespWin.Visible = true; pvpRespWin.MoveToFront();
            return true;
        }

        void TickPvp(float askLeft)
        {
            if (pvpRespWin != null && pvpRespWin.Visible)
            {
                if (pvpRespView.N<UiGauge>("INTER_HANDSHAKE_RESPONSE_AUTODENY_GREEN_GAGE002") is UiGauge g) g.Value = askLeft / 15f;
                pvpRespView.SetText("PVP_RESPONSE_BETTING_PIECE_WAIT_TIME_TEXT", $"{Mathf.CeilToInt(Mathf.Max(0, askLeft))} s");
            }
            var net = Net;
            bool dueling = net != null && net.DuelName != "";
            if (pvpTimeWin != null)
            {
                pvpTimeWin.Visible = dueling;
                if (dueling)
                {
                    string t = Sim.DuelPaused ? "Prepare-se..." : net.DuelEnds > 0 ? $"{(int)(System.Math.Max(0, net.DuelEnds - net.Clock) / 60)}:{(int)System.Math.Max(0, net.DuelEnds - net.Clock) % 60:00}" : "Sem limite";
                    pvpTimeView.SetText("INTER_PVP_REMAIN_TIME_TEXT", t);
                    pvpScore.Text = $"{C.Name} {net.DuelMine} × {net.DuelTheirs} {net.DuelName}";
                }
            }
            if (pkBarWin != null)
            {
                pkBarWin.Visible = C.PkPoints > 0 || dueling;
                if (pkBarView.N<UiGauge>("INTER_PK_POINT_GAGE") is UiGauge pg) pg.Value = C.PkPoints / (float)Character.PkMax;
                pkBarWin.TooltipText = $"Pontos PK: {C.PkPoints}/{Character.PkMax} (cada duelo vencido vale 1; cheio vira um Orbe da Vida)";
            }
            // Orbe da Vida aberto: mostra o que saiu
            if (pkItemWin != null && Sim.LastLifeOrb.Count > 0 && Sim.LastLifeOrb.GetHashCode() != lifeOrbSeen)
            {
                lifeOrbSeen = Sim.LastLifeOrb.GetHashCode();
                var got = Sim.LastLifeOrb;
                pkItemView.Show("INTER_PK_GET_ITEM_ONE_GROUP", got.Count == 1);
                pkItemView.Show("INTER_PK_GET_ITEM_TWO_GROUP", got.Count == 2);
                pkItemView.Show("INTER_PK_GET_ITEM_THREE_GROUP", got.Count >= 3);
                string[][] slots = { new[] { "ONE_ONE" }, new[] { "TWO_ONE", "TWO_TWO" }, new[] { "THREE_ONE", "THREE_TWO", "THREE_THREE" } };
                var row = slots[System.Math.Min(3, got.Count) - 1];
                for (int i = 0; i < row.Length; i++)
                    if (pkItemView.N<UiSlot>($"INTER_PK_ITEM_{row[i]}_SLOT") is UiSlot s && Db.Item(got[i]) is var it && it != null)
                    { s.Icon = UiKit.ItemIcon(it); s.TooltipText = UiKit.ItemTooltip(it, got[i]); s.QueueRedraw(); }
                pkItemWin.Visible = true; pkItemWin.MoveToFront();
            }
        }
    }
}
