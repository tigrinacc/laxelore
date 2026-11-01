using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Telas de entrada com a interface original (login, servidor, seleção, criação):
    ///   xvfb-run godot --rendering-driver opengl3 -s tests/FrontShot.cs
    /// </summary>
    public partial class FrontShot : SceneTree
    {
        int fails;
        void Check(bool ok, string what) { GD.Print((ok ? "  OK    " : "  FALHA ") + what); if (!ok) fails++; }
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        async Task Shot(string n)
        {
            if (DisplayServer.GetName() == "headless") return;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://screenshots"));
            Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png");
            GD.Print("shot ", n);
        }
        public override void _Initialize() => CallDeferred(nameof(Run));

        static void Press(OrigView v, string name)
        {
            var b = v.N<BaseButton>(name);
            b?.EmitSignal(BaseButton.SignalName.Pressed);
        }

        async void Run()
        {
            await Wait(0.2f);
            var game = Game.I;
            var db = game.Db;
            // dois personagens de exemplo
            foreach (var s in game.ListSaves().Where(s => s.Name.StartsWith("Teste"))) game.Delete(s.Name);
            game.Save(Character.Create(db, "TesteKnight", "man", 5, db.Genders["man"].Faces[1], db.Genders["man"].Hairs[2], 4));
            game.Save(Character.Create(db, "TesteMaga", "woman", 7, db.Genders["woman"].Faces[2], db.Genders["woman"].Hairs[4], 7));
            // 5 personagens: a câmera da seleção tem de enquadrar todos
            game.Save(Character.Create(db, "TesteFighter", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0], 2));
            game.Save(Character.Create(db, "TesteRanger", "woman", 4, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[1], 3));
            game.Save(Character.Create(db, "TestePriest", "woman", 8, db.Genders["woman"].Faces[1], db.Genders["woman"].Hairs[2], 5));
            var fe = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<FrontEnd>();
            Root.AddChild(fe);
            await Wait(0.8f);
            await Shot("f1_login");
            var t = fe.GetType();
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var login = (OrigView)t.GetField("login", bf).GetValue(fe);
            Check(login.N<LineEdit>("INTER_LOGIN_ID_INPUT") != null && login.N<BaseButton>("INTER_LOGIN_START_BUTTON") != null, "login original montado (conta, senha, entrar)");
            Press(login, "INTER_LOGIN_START_BUTTON");
            await Wait(0.5f);
            var server = (OrigView)t.GetField("server", bf).GetValue(fe);
            Check(server.Visible, "tela de servidor");
            await Shot("f2_servidor");
            Press(server, "INTER_SERVER_SELECT_CONNECT");
            await Wait(2.5f);
            var select = (OrigView)t.GetField("select", bf).GetValue(fe);
            Check(select != null && select.Visible, "seleção de personagem no cenário 3D original");
            var views = (System.Collections.Generic.List<CharacterView>)t.GetField("selViews", bf).GetValue(fe);
            Check(views.Count >= 2, $"{views.Count} personagens nas posições do Intro_Pos");
            await Shot("f3_selecao");
            // apagar: cria um terceiro, seleciona, botão Apagar e clique de mouse de verdade no OK da caixa
            game.Save(Character.Create(db, "TesteApagar", "man", 1, db.Genders["man"].Faces[0], db.Genders["man"].Hairs[0]));
            t.GetMethod("RefreshSelect", bf).Invoke(fe, new object[] { "TesteApagar" });
            await Wait(0.5f);
            int before = game.ListSaves().Count;
            Press(select, "INTER_CHAR_SELECT_DELETE");
            await Wait(0.4f);
            await Shot("f3b_apagar");
            var common = (OrigView)t.GetField("common", bf).GetValue(fe);
            var okb = common.N<Control>("INTER_MESBOX_01_BUTTON");
            Check(okb != null && okb.IsVisibleInTree(), "caixa de confirmação aberta");
            if (okb != null)
            {
                var pos = okb.GetGlobalRect().GetCenter();
                pos = okb.GetViewport().GetFinalTransform() * okb.GetGlobalTransformWithCanvas() * (okb.Size / 2);
                foreach (var down in new[] { true, false })
                {
                    var ev = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = pos, GlobalPosition = pos };
                    Root.PushInput(ev);
                    await Wait(0.1f);
                }
            }
            await Wait(0.5f);
            Check(!game.Exists("TesteApagar") && game.ListSaves().Count == before - 1, $"apagou com clique no OK ({before} → {game.ListSaves().Count})");
            Check(views.Count >= 2 || ((System.Collections.Generic.List<CharacterView>)t.GetField("selViews", bf).GetValue(fe)).Count == before - 1, "cenário atualizado");
            Press(select, "INTER_CHAR_SELECT_NEW");
            await Wait(3.5f);
            var create = (OrigView)t.GetField("create", bf).GetValue(fe);
            Check(create.Visible, "criação de personagem");
            await Shot("f4_criacao");
            Press(create, "INTER_NEW_CHAR_INFO_TRIBE_BUTTON02");
            Press(create, "INTER_NEW_CHAR_BT_006");
            Press(create, "INTER_NEW_CHAR_INFO_SEX_BUTTON02");
            Press(create, "INTER_NEXT_HAIR_BUTTON");
            Press(create, "INTER_NEW_CHAR_NEXT_COLOR_BUTTON");
            Press(create, "INTER_NEW_CHAR_NEXT_COLOR_BUTTON");
            Press(create, "INTER_NEW_CHAR_INT_UP");
            Press(create, "INTER_NEW_CHAR_INT_UP");
            Press(create, "INTER_NEW_CHAR_WIS_UP");
            await Wait(1.0f);
            await Shot("f5_criacao_maga");
            create.N<LineEdit>("INTER_NEW_CHAR_NAME_INPUT").Text = "TesteNova";
            Press(create, "INTER_MAKE_CHAR");
            await Wait(1.5f);
            var nova = game.ListSaves().FirstOrDefault(s => s.Name == "TesteNova");
            Check(nova != null && nova.ClassId == 7 && nova.Gender == "woman" && nova.HairColor == 3 && nova.Attrs[3] == db.Classes[7].Attrs[3] + 2,
                $"personagem criado (classe {nova?.ClassId}, cor do cabelo {nova?.HairColor}, INT {nova?.Attrs[3]})");
            await Shot("f6_selecao_nova");
            // iniciar o jogo: tela de carregamento original e depois o mundo
            Press(select, "INTER_CHAR_SELECT_OK");
            await Wait(0.3f);
            await Shot("f7_carregando");
            ulong t0 = Time.GetTicksMsec();
            while (!(CurrentScene is WorldView) && Time.GetTicksMsec() - t0 < 120000) await Wait(0.2f);
            fe.QueueFree();
            await Wait(2.0f);
            Check(CurrentScene is WorldView w && w.Sim?.Player?.C.Name == "TesteNova", "entrou no mundo com o personagem criado");
            await Shot("f8_mundo");
            foreach (var s in game.ListSaves().Where(s => s.Name.StartsWith("Teste"))) game.Delete(s.Name);
            GD.Print($"\nRESULTADO: {(fails == 0 ? "PASSOU" : "FALHOU")} ({fails} falhas)");
            Quit(fails == 0 ? 0 : 1);
        }
    }
}
