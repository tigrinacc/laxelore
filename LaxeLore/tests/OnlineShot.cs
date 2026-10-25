using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Net;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Jogo online no cliente: precisa do servidor rodando (porta em LAXELORE_PORT, padrão 7272). O jogador "Alfa" é o
    /// cliente Godot; "Beta" é um segundo cliente sem tela (núcleo) que convida para o grupo, abre a troca e fala no chat.
    /// Capturas em screenshots/online_*.png.
    /// </summary>
    public partial class OnlineShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) { Beta(); await ToSignal(this, SceneTree.SignalName.ProcessFrame); } }
        async Task Shot(string n) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png"); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        Simulation bsim; OnlineClient bnet; ulong bLast;
        void Beta()
        {
            if (bnet == null) return;
            ulong now = Time.GetTicksMsec();
            float dt = bLast == 0 ? 0.016f : (now - bLast) / 1000f;
            bLast = now;
            bnet.Update(dt); bsim.Tick(dt); bsim.Events.Clear();
        }

        async void Run()
        {
            try { await Body(); }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); Quit(1); }
        }

        async Task Body()
        {
            await Wait(0.2f);
            var game = Game.I; var db = game.Db;
            string port = System.Environment.GetEnvironmentVariable("LAXELORE_PORT") ?? "7272";
            var c = Character.Create(db, "Alfa", "man", 1, db.Genders["man"].Faces[1], db.Genders["man"].Hairs[2], 4);
            FullCharacter.Apply(db, c);
            c.Level = 60;
            c.Equip.Clear();
            foreach (var id in FullCharacter.BestGear(db, db.Classes[1], 60)) c.Equip[db.Item(id).Slot] = id;
            c.MapId = 40006;
            game.Current = c;
            game.ServerAddress = "127.0.0.1:" + port;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(3f);
            Check(w.Sim.NetRole == SimRole.Client && game.Net != null && game.Net.Connected, $"Alfa online ({game.ServerAddress})");

            // Beta: segundo cliente (sem tela) ao lado do Alfa
            var bc = Character.Create(db, "Beta", "woman", 4, db.Genders["woman"].Faces[2], db.Genders["woman"].Hairs[3], 6);
            FullCharacter.Apply(db, bc);
            bc.Level = 58; bc.Equip.Clear();
            foreach (var id in FullCharacter.BestGear(db, db.Classes[4], 58)) bc.Equip[db.Item(id).Slot] = id;
            bc.MapId = 40006; bc.X = w.Sim.Player.X + 2.2f; bc.Z = w.Sim.Player.Z + 0.8f;
            var md = db.Maps[40006];
            bsim = new Simulation(db, md, TerrainGrid.Load(game.Files.ReadBytes($"assets/maps/{md.Folder}.grid")), 0, SimRole.Client);
            bsim.AddPlayer(bc);
            bnet = new OnlineClient(db);
            Check(bnet.Connect("127.0.0.1", int.Parse(port), bc) == "" && bnet.WaitWelcome() == "", "Beta online");
            bnet.Attach(bsim, false);
            await Wait(2f);
            var remote = w.Sim.Entities.Values.OfType<PlayerEntity>().FirstOrDefault(p => p.Remote);
            Check(remote != null && remote.Name == "Beta", "Alfa vê a Beta no mapa");
            w.Rig.Dist = 5.5f; w.Rig.Pitch = Mathf.DegToRad(-18);
            bnet.Say("all", "Oi, Alfa! Bora caçar?");
            await Wait(1.2f);
            await Shot("online_0_beta");

            // grupo: Beta convida, o Alfa aceita pela janela de pedido
            bnet.PartyInvite("Alfa");
            await Wait(1f);
            var askWin = w.Hud.FindChildren("INTER_HANDSHAKE_RESPONSE_WINDOW", "", true, false).OfType<Control>().FirstOrDefault();
            Check(askWin != null && askWin.Visible, "janela de pedido de grupo apareceu");
            await Shot("online_1_pedido");
            GD.Print("    botão aceitar: ", w.Hud.FindChildren("INTER_HANDSHAKE_RESPONSE_BUTTON", "", true, false).Count);
            w.Hud.AnswerAsk(true);
            await Wait(2f);
            Check(game.Net.Party.Count == 2, "grupo Alfa + Beta");
            bnet.Say("party", "Grupo fechado!");
            bnet.ClanCreate("Guardiões");
            await Wait(1f);
            bnet.ClanInvite("Alfa");
            await Wait(1f);
            w.Hud.AnswerAsk(true);
            await Wait(1.5f);
            Check(game.Net.ClanName == "Guardiões", "Alfa entrou no clã Guardiões");
            await Shot("online_2_grupo");

            // comunidade (P)
            w.Hud.ToggleCommunity();
            await Wait(0.5f);
            Check(w.Hud.CommunityOpen, "janela de comunidade aberta");
            await Shot("online_3_comunidade");
            w.Hud.ToggleCommunity();

            // troca: Beta pede, Alfa aceita, Beta oferece um item
            bnet.TradeRequest("Alfa");
            await Wait(1f);
            w.Hud.AnswerAsk(true);
            await Wait(1f);
            Check(w.Hud.TradeOpen, "janela de troca aberta");
            var gift = bc.Equip.Values.First();
            bc.Inventory.Add(gift);
            bnet.TradeOffer(new System.Collections.Generic.List<string> { gift }, 1500);
            await Wait(1f);
            await Shot("online_4_troca");
            int before = c.Inventory.Count(x => x == gift);
            bnet.TradeOk();
            w.Hud.TradeReady();
            await Wait(1.5f);
            Check(c.Inventory.Count(x => x == gift) == before + 1 && !w.Hud.TradeOpen, $"Alfa recebeu {db.Item(gift)?.Name} na troca");

            // menu do jogador (clique na Beta)
            w.Hud.ShowPlayerMenu(w.Sim.Entities.Values.OfType<PlayerEntity>().First(p => p.Remote));
            await Wait(0.4f);
            await Shot("online_5_menu");

            bnet.Dispose();
            await Wait(1.5f);
            Check(!w.Sim.Entities.Values.OfType<PlayerEntity>().Any(p => p.Remote), "Beta saiu do mapa");
            game.Disconnect();
            GD.Print($"RESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
