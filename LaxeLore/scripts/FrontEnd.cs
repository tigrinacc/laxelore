using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;

namespace LaxeLore
{
    /// <summary>
    /// Telas de entrada com a interface original (GameUI.UID): login → servidor →
    /// seleção de personagem (cenário 3D original) → criação de personagem.
    /// </summary>
    public partial class FrontEnd : Node
    {
        enum Mode { Login, Server, Select, Create }

        Game game;
        GameDb Db => game.Db;
        Mode mode;
        CanvasLayer layer;
        UiScreen screen;
        OrigView login, server, select, create, common;
        IntroStage stage;
        MsgBox msg;

        // seleção
        List<Character> saves = new List<Character>();
        readonly List<CharacterView> selViews = new List<CharacterView>();
        int selected = -1;
        Node3D selFx;

        // criação
        CharacterView preview;
        int tribe, classIdx, faceIdx, hairIdx, hairColor = 1;
        string gender = "man";
        readonly int[] bonus = new int[5];
        float previewYaw;
        int previewSpin;

        public override void _Ready()
        {
            game = Game.I;
            Sfx.I?.FrontMusic();
            OrigUiDb.Load();
            layer = new CanvasLayer { Layer = 5 };
            AddChild(layer);
            screen = new UiScreen();
            layer.AddChild(screen);
            common = OrigView.Build("INTER_LOADGROUP_COMMON");
            screen.AddChild(common);
            foreach (var n in new[] { "INTER_LOAD_GROUP", "INTER_MESSAGEBOX_GROUP" }) common.Show(n, false);
            msg = new MsgBox(common);
            BuildLogin();
            BuildServer();
            var start = game.FrontStart;
            game.FrontStart = "";
            Go(start == "select" ? Mode.Select : start == "server" ? Mode.Server : Mode.Login);
        }

        // ================================================================ telas
        void Go(Mode m)
        {
            mode = m;
            login.Visible = m == Mode.Login;
            server.Visible = m == Mode.Server;
            if (m == Mode.Select || m == Mode.Create) EnsureStage();
            if (select != null) select.Visible = m == Mode.Select;
            if (create != null) create.Visible = m == Mode.Create;
            if (stage != null) stage.Visible = m == Mode.Select || m == Mode.Create;
            if (m == Mode.Select) { stage.ToSelect(); RefreshSelect(); }
            if (m == Mode.Create) { stage.ToCreate(); ResetCreate(); }
            if (preview != null) preview.Visible = m == Mode.Create;
            foreach (var v in selViews) v.Visible = m == Mode.Select;
            if (selFx != null && IsInstanceValid(selFx)) selFx.Visible = m == Mode.Select;
        }

        void EnsureStage()
        {
            if (stage != null) return;
            stage = new IntroStage { Name = "IntroStage" };
            AddChild(stage);
            select = OrigView.Build("INTER_CHAR_SELECT_GROUP");
            screen.AddChild(select);
            screen.MoveChild(select, 0);
            create = OrigView.Build("INTER_NEW_CHAR_GROUP");
            screen.AddChild(create);
            screen.MoveChild(create, 0);
            WireSelect();
            WireCreate();
        }

        // ---------------------------------------------------------------- login
        void BuildLogin()
        {
            login = OrigView.Build("INTER_LOGIN_GROUP");
            screen.AddChild(login);
            login.Show("INTER_TEST_TEXT", false);
            login.Show("INTER_TEST_TEXT2", false);
            // conta local: não há servidor de contas ainda, então só o nome importa
            login.Show("INTER_LOGIN_NEW_ACCOUNT_BUTTON", false);
            login.Show("INTER_LOGIN_OPTION_BUTTON", false);
            var id = login.N<LineEdit>("INTER_LOGIN_ID_INPUT");
            var pw = login.N<LineEdit>("INTER_LOGIN_PW_INPUT");
            if (pw != null) { pw.Secret = true; pw.PlaceholderText = "(opcional)"; }
            if (id != null)
            {
                id.Text = game.Account;
                id.MaxLength = 16;
                id.TextSubmitted += _ => DoLogin();
                id.CallDeferred(Control.MethodName.GrabFocus);
            }
            if (pw != null) pw.TextSubmitted += _ => DoLogin();
            login.OnPress("INTER_LOGIN_START_BUTTON", DoLogin);
            login.OnPress("INTER_LOGIN_EXIT_BUTTON", () => GetTree().Quit());
            login.SetText("INTER_LOGIN_EXIT", "Sair");
        }

        void DoLogin()
        {
            var id = login.N<LineEdit>("INTER_LOGIN_ID_INPUT");
            string acc = id?.Text.Trim() ?? "";
            if (acc == "") { Sys("Digite o nome da sua conta."); return; }
            game.Account = acc;
            Go(Mode.Server);
        }

        // ---------------------------------------------------------------- servidor
        void BuildServer()
        {
            server = OrigView.Build("INTER_SERVER_GROUP");
            screen.AddChild(server);
            // dois "servidores": jogar sozinho (o mundo roda no seu computador) ou online (servidor do LaxeLore, pasta server/)
            var list = server.N("INTER_SERVER_SELECT_LIST_CONTROL");
            if (list != null)
            {
                var hl = new ColorRect { Color = new Color(0.9f, 0.6f, 0.2f, 0.25f), Position = new Vector2(2, 2), Size = new Vector2(list.Size.X - 24, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
                list.AddChild(hl);
                void Line(int i, string text)
                {
                    var b = new Button { Text = text, Flat = true, Alignment = HorizontalAlignment.Left, Position = new Vector2(4, 2 + i * 20), Size = new Vector2(list.Size.X - 26, 18), FocusMode = Control.FocusModeEnum.None, Name = "Server" + i };
                    b.AddThemeFontOverride("font", OrigView.UiFont);
                    b.AddThemeFontSizeOverride("font_size", 12);
                    b.AddThemeColorOverride("font_color", new Color(1, 0.9f, 0.6f));
                    b.Pressed += () => { online = i == 1; hl.Position = new Vector2(2, 2 + i * 20); if (addr != null) addr.Visible = online; };
                    list.AddChild(b);
                }
                Line(0, "LaxeLore (sozinho)");
                Line(1, "LaxeLore online");
                addr = new LineEdit { Text = game.ServerAddress != "" ? game.ServerAddress : "127.0.0.1", Position = new Vector2(4, 46), Size = new Vector2(list.Size.X - 26, 20), PlaceholderText = "endereço do servidor (ex.: 127.0.0.1:7171)" };
                addr.AddThemeFontSizeOverride("font_size", 11);
                list.AddChild(addr);
                online = game.ServerAddress != "";
                hl.Position = new Vector2(2, 2 + (online ? 20 : 0));
                addr.Visible = online;
            }
            ListLine(server.N("INTER_CHANNEL_SELECT_LIST_CONTROL"), "Canal 1");
            foreach (var n in new[] { "INTER_SERVER_SELECT_SCROLL_BAR", "INTER_CHANNEL_SELECT_SCROLL_BAR" }) server.Show(n, false);
            server.OnPress("INTER_SERVER_SELECT_CONNECT", () =>
            {
                game.ServerAddress = online ? (addr?.Text.Trim() ?? "") : "";
                if (online && game.ServerAddress == "") { Sys("Escreva o endereço do servidor."); return; }
                Go(Mode.Select);
            });
            server.OnPress("INTER_SERVER_SELECT_BACK", () => Go(Mode.Login));
        }

        bool online;
        LineEdit addr;

        static void ListLine(Control list, string text)
        {
            if (list == null) return;
            var hl = new ColorRect { Color = new Color(0.9f, 0.6f, 0.2f, 0.25f), Position = new Vector2(2, 2), Size = new Vector2(list.Size.X - 24, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
            list.AddChild(hl);
            var l = new Label { Text = text, Position = new Vector2(6, 2), Size = new Vector2(list.Size.X - 28, 18), MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", OrigView.UiFont);
            l.AddThemeFontSizeOverride("font_size", 12);
            l.AddThemeColorOverride("font_color", new Color(1, 0.9f, 0.6f));
            list.AddChild(l);
        }

        // ---------------------------------------------------------------- seleção
        void WireSelect()
        {
            select.OnPress("INTER_CHAR_SELECT_NEW", () =>
            {
                if (saves.Count >= 5) { Sys("Máximo de 5 personagens."); return; }
                Go(Mode.Create);
            });
            select.OnPress("INTER_CHAR_SELECT_DELETE", AskDelete);
            // "Novo personagem" não cabe nos 91 px do original: os dois botões ficam mais largos, com o texto centrado
            foreach (var n in new[] { "INTER_CHAR_SELECT_NEW", "INTER_CHAR_SELECT_DELETE" })
                if (select.N(n) is Control bt)
                {
                    bt.Size = new Vector2(128, bt.Size.Y);
                    foreach (var l in bt.GetChildren().OfType<Label>())
                    {
                        l.Position = Vector2.Zero; l.Size = bt.Size;
                        l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center;
                        l.ClipText = false;
                    }
                }
            select.OnPress("INTER_CHAR_SELECT_OK", Start);
            select.OnPress("INTER_CHAR_SELECT_LOGIN", () => Go(Mode.Login));
        }

        void RefreshSelect(string pick = null)
        {
            foreach (var v in selViews) v.QueueFree();
            selViews.Clear();
            saves = game.ListSaves().Take(5).ToList();
            for (int i = 0; i < saves.Count && i < stage.SelectSlots.Count; i++)
            {
                var cv = new CharacterView { Name = "Sel" + i };
                stage.AddChild(cv);
                cv.GlobalTransform = stage.Facing(stage.SelectSlots[i], false);
                cv.Build(Db, saves[i]);
                cv.Sync(IntroStage.IdleOf(Db, saves[i]), 1, true, 1);
                selViews.Add(cv);
            }
            int idx = pick != null ? saves.FindIndex(s => s.Name == pick) : -1;
            if (idx < 0) idx = saves.FindIndex(s => s.Name == game.Current?.Name);
            if (idx < 0 && saves.Count > 0) idx = 0;
            Pick(idx);
        }

        void Pick(int i)
        {
            selected = i;
            if (selFx != null && IsInstanceValid(selFx)) selFx.QueueFree();
            selFx = null;
            var c = i >= 0 && i < saves.Count ? saves[i] : null;
            select.Show("INTER_CHAR_SELECT_INFO", c != null);
            ((BaseButton)select.N("INTER_CHAR_SELECT_OK")).Disabled = c == null;
            ((BaseButton)select.N("INTER_CHAR_SELECT_DELETE")).Disabled = c == null;
            if (c == null) return;
            select.SetText("INTER_CHAR_SELECT_INFO_NAME_INPUT", c.Name);
            select.SetText("INTER_CHAR_SELECT_INFO_LEVEL_INPUT", c.Level.ToString());
            select.SetText("INTER_CHAR_SELECT_INFO_CLAN_INPUT", "-");
            var cls = c.Class(Db);
            select.SetText("INTER_CHAR_SELECT_INFO_TRIBE_INPUT", cls?.Tribe ?? "");
            select.SetText("INTER_CHAR_SELECT_INFO_CLASS_INPUT", ClassName(c.ClassId));
            // nomes "Nível / Clã / Tribo / Classe" (o original deixava o código preencher)
            var labels = select.All("INTER_NEW_TEXT").OfType<Label>().Where(l => l.GetParent()?.GetParent()?.Name.ToString().StartsWith("INTER_NEW_GROUP") == true)
                .OrderBy(l => l.GetParent<Control>().Position.Y).ToList();
            string[] names = { "Nível", "Clã", "Tribo", "Classe" };
            for (int k = 0; k < labels.Count && k < 4; k++) labels[k].Text = names[k];
            selFx = Fx.Spawn(stage, "42108140", selViews[i].GlobalPosition + Vector3.Up * 0.05f, selViews[i], 1.2f, true);
        }

        public override void _UnhandledInput(InputEvent e)
        {
            if (mode == Mode.Select && e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                var pos = GetViewport().GetMousePosition();
                int best = -1;
                float bd = 90;
                for (int i = 0; i < selViews.Count; i++)
                {
                    var s = stage.Screen(selViews[i].GlobalPosition + Vector3.Up * 1.0f);
                    if (s == null) continue;
                    float d = s.Value.DistanceTo(pos);
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0)
                {
                    if (best == selected && mb.DoubleClick) Start();
                    else Pick(best);
                }
            }
            if (e is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.Enter && mode == Mode.Select) Start();
        }

        void AskDelete()
        {
            if (selected < 0 || selected >= saves.Count) return;
            var c = saves[selected];
            msg.Confirm($"Apagar o personagem {c.Name}?\nIsso não pode ser desfeito.", () =>
            {
                if (!game.Delete(c.Name)) { Sys($"Não foi possível apagar {c.Name}."); return; }
                Sfx.I?.Ui("close");
                RefreshSelect();
            });
        }

        void Start()
        {
            if (selected < 0 || selected >= saves.Count) return;
            game.Play(saves[selected]);
        }

        // ---------------------------------------------------------------- criação
        static readonly string[] AttrInputs = { "INTER_NEW_CHAR_STR_INPUT", "INTER_NEW_CHAR_CON_INPUT", "INTER_NEW_CHAR_AGI_INPUT", "INTER_NEW_CHAR_INT_INPUT", "INTER_NEW_CHAR_WIS_INPUT" };
        static readonly string[] AttrKeys = { "STR", "CON", "AGI", "INT", "WIS" };

        void WireCreate()
        {
            for (int t = 0; t < 2; t++)
            {
                int tt = t;
                create.OnPress($"INTER_NEW_CHAR_INFO_TRIBE_BUTTON0{t + 1}", () => { tribe = tt; classIdx = tt * 4; RefreshCreate(); });
            }
            for (int k = 0; k < 8; k++)
            {
                int kk = k;
                create.OnPress($"INTER_NEW_CHAR_BT_00{k}", () => { classIdx = kk; Array5Clear(); RefreshCreate(); });
            }
            create.OnPress("INTER_NEW_CHAR_INFO_SEX_BUTTON01", () => SetGender("man"));
            create.OnPress("INTER_NEW_CHAR_INFO_SEX_BUTTON02", () => SetGender("woman"));
            create.OnPress("INTER_PREV_FACE_BUTTON", () => { faceIdx = Wrap(faceIdx - 1, G.Faces.Count); RefreshCreate(); });
            create.OnPress("INTER_NEXT_FACE_BUTTON", () => { faceIdx = Wrap(faceIdx + 1, G.Faces.Count); RefreshCreate(); });
            create.OnPress("INTER_PREV_HAIR_BUTTON", () => { hairIdx = Wrap(hairIdx - 1, G.Hairs.Count); RefreshCreate(); });
            create.OnPress("INTER_NEXT_HAIR_BUTTON", () => { hairIdx = Wrap(hairIdx + 1, G.Hairs.Count); RefreshCreate(); });
            create.OnPress("INTER_NEW_CHAR_PREV_COLOR_BUTTON", () => { hairColor = Wrap(hairColor - 2, 9) + 1; RefreshCreate(); });
            create.OnPress("INTER_NEW_CHAR_NEXT_COLOR_BUTTON", () => { hairColor = Wrap(hairColor, 9) + 1; RefreshCreate(); });
            for (int a = 0; a < 5; a++)
            {
                int aa = a;
                create.OnPress($"INTER_NEW_CHAR_{AttrKeys[a]}_UP", () => { if (Remaining > 0) { bonus[aa]++; RefreshCreate(); } });
                create.OnPress($"INTER_NEW_CHAR_{AttrKeys[a]}_DOWN", () => { if (bonus[aa] > 0) { bonus[aa]--; RefreshCreate(); } });
            }
            create.OnPress("INTER_MAKE_CHAR", () => MakeChar(false));
            // atalho de teste: personagem no máximo (último estágio, nível 100, ouro, skills e melhor equipamento)
            if (create.N("INTER_MAKE_CHAR") is Control mk && mk.GetParent() is Control mkParent)
            {
                var full = UiKit.OrigButton("CRIAR PERSONAGEM FULL", () => MakeChar(true), new Vector2(170, mk.Size.Y));
                full.Name = "LAXE_MAKE_CHAR_FULL";
                full.TooltipText = "Cria a classe escolhida já no último estágio, nível máximo, ouro máximo,\ntodas as skills no máximo e o melhor equipamento do jogo.";
                mkParent.AddChild(full);
                full.Position = mk.Position + new Vector2(-188, 0);
                full.Size = new Vector2(170, mk.Size.Y);
            }
            create.SetText("INTER_NEW_CHAR_COLOR_SELECT", "Cor");
            // rótulo centralizado na caixa e número encostado à direita (evita "Cor1/9" grudado)
            foreach (var k in new[] { "FACE", "HAIR", "COLOR" })
            {
                foreach (var l in create.All($"INTER_NEW_CHAR_{k}_SELECT").OfType<Label>()) l.HorizontalAlignment = HorizontalAlignment.Center;
                foreach (var l in create.All($"INTER_NEW_CHAR_{k}_TEXT").OfType<Label>()) l.HorizontalAlignment = HorizontalAlignment.Right;
            }
            for (int k = 1; k <= 8; k++)
                foreach (var l in create.All($"INTER_NEW_CHAR_CLASS_0{k}").OfType<Label>()) l.AddThemeFontSizeOverride("font_size", 10);
            create.OnPress("INTER_NEW_CHAR_BACK", () => Go(Mode.Select));
            foreach (var (n, dir) in new[] { ("INTER_NEWCHAR_ROTATE_LEFT", -1), ("INTER_NEWCHAR_ROTATE_RIGHT", 1) })
            {
                var b = create.N<BaseButton>(n);
                if (b == null) continue;
                int d = dir;
                b.ButtonDown += () => previewSpin = d;
                b.ButtonUp += () => previewSpin = 0;
            }
            create.OnPress("INTER_NEWCHAR_ROTATE_RESET", () => previewYaw = 0);
            var name = create.N<LineEdit>("INTER_NEW_CHAR_NAME_INPUT");
            if (name != null)
            {
                name.MaxLength = 15;
                name.PlaceholderText = OrigUiDb.Text(158);
                name.TextSubmitted += _ => MakeChar(false);
            }
            // as imagens de "selecionado"/"mouse em cima" dos símbolos
            foreach (var b in create.All("INTER_NEW_CHAR_INFO_TRIBE_BUTTON01").Concat(create.All("INTER_NEW_CHAR_INFO_TRIBE_BUTTON02"))
                     .Concat(Enumerable.Range(0, 8).SelectMany(k => create.All($"INTER_NEW_CHAR_BT_00{k}"))).OfType<BaseButton>())
            {
                var over = SymbolOverlay(b, 1);
                if (over == null) continue;
                b.MouseEntered += () => over.Visible = true;
                b.MouseExited += () => over.Visible = false;
            }
        }

        /// <summary>Filho imagem do botão de símbolo: 0 = "Select" (selecionado), 1 = "Over".</summary>
        static Control SymbolOverlay(Control b, int which)
        {
            var imgs = b.GetChildren().OfType<TextureRect>().Where(t => t.Name.ToString().StartsWith("INTER_NEW_IMAGE")).ToList();
            // a ordem na árvore é invertida (o 1º da lista original fica por cima)
            var byFile = imgs.FirstOrDefault(t => OrigUiDb.Get((int)t.GetMeta("ui_id"))?.Img?.File.Contains(which == 0 ? "select" : "over") == true);
            return byFile;
        }

        GenderDef G => Db.Genders[gender];
        static int Wrap(int v, int n) => n <= 0 ? 0 : ((v % n) + n) % n;
        int Remaining => Character.CreationPoints - bonus.Sum();
        void Array5Clear() { for (int i = 0; i < 5; i++) bonus[i] = 0; }

        void SetGender(string g)
        {
            gender = g;
            faceIdx = Mathf.Min(faceIdx, G.Faces.Count - 1);
            hairIdx = Mathf.Min(hairIdx, G.Hairs.Count - 1);
            RefreshCreate();
        }

        void ResetCreate()
        {
            tribe = 0; classIdx = 0; faceIdx = 0; hairIdx = 0; hairColor = 1; gender = "man"; previewYaw = 0;
            Array5Clear();
            var name = create.N<LineEdit>("INTER_NEW_CHAR_NAME_INPUT");
            if (name != null) { name.Text = ""; name.CallDeferred(Control.MethodName.GrabFocus); }
            if (preview == null)
            {
                preview = new CharacterView { Name = "Preview" };
                stage.AddChild(preview);
            }
            RefreshCreate();
        }

        int ClassId => Db.CreatableClasses.Count > classIdx ? Db.CreatableClasses[classIdx] : 1;

        string ClassName(int id) => id >= 1 && id <= 8 ? OrigUiDb.Text(551 + id) : (Db.Classes.TryGetValue(id, out var c) ? c.Name : "");

        void RefreshCreate()
        {
            if (create == null) return;
            // tribo
            for (int t = 0; t < 2; t++)
            {
                var b = create.N($"INTER_NEW_CHAR_INFO_TRIBE_BUTTON0{t + 1}");
                if (b != null && SymbolOverlay(b, 0) is Control sel) sel.Visible = tribe == t;
            }
            // classes da tribo (Tempskron: 0..3, Morion: 4..7)
            for (int k = 0; k < 8; k++)
            {
                var b = create.N($"INTER_NEW_CHAR_BT_00{k}");
                if (b == null) continue;
                b.Visible = k / 4 == tribe;
                if (SymbolOverlay(b, 0) is Control sel) sel.Visible = k == classIdx;
                if (SymbolOverlay(b, 1) is Control over) over.Visible = false;
            }
            // descrição: tribo + classe
            create.Show("INTER_NEW_CHAR_DESC_TEMSCRON", false);
            create.Show("INTER_NEW_CHAR_DESC_MORION", false);
            for (int k = 1; k <= 8; k++) create.Show($"INTER_NEW_CHAR_DESC_CLASS0{k}", k == classIdx + 1);
            // gênero
            if (create.N<BaseButton>("INTER_NEW_CHAR_INFO_SEX_BUTTON01") is BaseButton m) { m.ToggleMode = true; m.SetPressedNoSignal(gender == "man"); m.QueueRedraw(); }
            if (create.N<BaseButton>("INTER_NEW_CHAR_INFO_SEX_BUTTON02") is BaseButton w) { w.ToggleMode = true; w.SetPressedNoSignal(gender == "woman"); w.QueueRedraw(); }
            create.SetText("INTER_NEW_CHAR_FACE_TEXT", $"{faceIdx + 1}/{G.Faces.Count}");
            create.SetText("INTER_NEW_CHAR_HAIR_TEXT", $"{hairIdx + 1}/{G.Hairs.Count}");
            create.SetText("INTER_NEW_CHAR_COLOR_TEXT", $"{hairColor}/9");
            // atributos
            var cls = Db.Classes[ClassId];
            for (int a = 0; a < 5; a++)
                create.SetText(AttrInputs[a], (cls.Attrs[a] + bonus[a]).ToString() + (bonus[a] > 0 ? $" (+{bonus[a]})" : ""));
            create.SetText("INTER_NEW_CHAR_REMAIN_INPUT", Remaining.ToString());
            // prévia
            var c = Character.Create(Db, "prévia", gender, ClassId, G.Faces[faceIdx], G.Hairs[hairIdx], hairColor);
            preview.Build(Db, c);
            preview.Sync(IntroStage.IdleOf(Db, c), 1, true, 2 + classIdx * 10 + (gender == "man" ? 0 : 5));
        }

        void MakeChar(bool full)
        {
            var name = create.N<LineEdit>("INTER_NEW_CHAR_NAME_INPUT")?.Text.Trim() ?? "";
            if (name.Length < 2) { Sys("Digite um nome com pelo menos 2 letras."); return; }
            if (name.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|', '.' }) >= 0) { Sys("O nome tem caracteres inválidos."); return; }
            if (game.Exists(name)) { Sys("Já existe um personagem com esse nome."); return; }
            var c = Character.Create(Db, name, gender, ClassId, G.Faces[faceIdx], G.Hairs[hairIdx], hairColor, (int[])bonus.Clone());
            if (full) FullCharacter.Apply(Db, c);
            game.Save(c);
            game.Current = c;
            Go(Mode.Select);
            RefreshSelect(name);
        }

        public override void _Process(double delta)
        {
            if (preview != null && mode == Mode.Create && stage != null)
            {
                previewYaw += previewSpin * (float)delta * 2.2f;
                var t = stage.Facing(stage.NewSlot, true);
                preview.GlobalTransform = new Transform3D(t.Basis.Rotated(Vector3.Up, previewYaw), t.Origin);
            }
        }

        void Sys(string text) => msg.Info(text);
    }

    /// <summary>
    /// Tela de 1024×768 (as coordenadas da interface original), centrada na janela.
    /// O projeto usa "canvas_items" com base 1024×768, então ela nunca fica menor que a tela.
    /// </summary>
    public partial class UiScreen : Control
    {
        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            Size = new Vector2(1024, 768);
            GetViewport().SizeChanged += Center;
            Center();
        }

        void Center()
        {
            var vs = GetViewportRect().Size;
            Position = ((vs - Size) / 2).Floor();
        }
    }

    /// <summary>Caixa de mensagem original (INTER_MEXBOX_01): aviso, confirmação ou número.</summary>
    public sealed class MsgBox
    {
        readonly OrigView view;
        readonly Control box, group;
        readonly UiButton ok;
        readonly UiButton cancel;
        readonly Label text;
        readonly LineEdit input;
        System.Action onOk;
        System.Action<long> onNumber;

        public MsgBox(OrigView commonView)
        {
            view = commonView;
            group = view.N("INTER_MESSAGEBOX_GROUP");
            box = view.N("INTER_MEXBOX_01");
            ok = view.N<UiButton>("INTER_MESBOX_01_BUTTON");
            input = view.N<LineEdit>("INTER_MESBOX_01_EDITBOX");
            if (box == null || ok == null) return;
            text = new Label
            {
                Position = new Vector2(16, 14), Size = new Vector2(box.Size.X - 32, 50), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            text.AddThemeFontOverride("font", OrigView.UiFont);
            text.AddThemeFontSizeOverride("font_size", 13);
            text.AddThemeColorOverride("font_color", new Color(0.95f, 0.9f, 0.8f));
            box.AddChild(text);
            ok.Position = new Vector2(box.Size.X / 2 - 95, box.Size.Y - 34);
            AddLabel(ok, OrigUiDb.Text(162));
            cancel = new UiButton { Def = OrigUiDb.Get("INTER_MESBOX_01_BUTTON"), Size = ok.Size, Position = new Vector2(box.Size.X / 2 + 4, box.Size.Y - 34) };
            box.AddChild(cancel);
            AddLabel(cancel, OrigUiDb.Text(70));
            ok.Pressed += Ok;
            cancel.Pressed += Close;
            if (input != null)
            {
                input.TextSubmitted += _ => Ok();
                var up = view.N<BaseButton>("INTER_MEBOX_01_UP_BUTTON");
                var down = view.N<BaseButton>("INTER_MEBOX_01_DOWN_BUTTON001");
                if (up != null) up.Pressed += () => input.Text = (Num() + 1).ToString();
                if (down != null) down.Pressed += () => input.Text = System.Math.Max(0, Num() - 1).ToString();
            }
        }

        static void AddLabel(Control b, string t)
        {
            var l = new Label { Text = t, Size = b.Size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", OrigView.UiFont);
            l.AddThemeFontSizeOverride("font_size", 12);
            l.AddThemeColorOverride("font_color", new Color(0.88f, 0.84f, 0.84f));
            l.AddThemeColorOverride("font_outline_color", new Color(0.32f, 0.19f, 0.1f));
            l.AddThemeConstantOverride("outline_size", 3);
            b.AddChild(l);
        }

        long Num() => long.TryParse(input?.Text.Trim().Replace(".", "") ?? "", out var n) ? n : 0;

        void Open(string t, bool showCancel, bool number)
        {
            if (box == null) { GD.Print(t); return; }
            text.Text = t;
            text.Size = new Vector2(box.Size.X - 32, number ? 30 : 50);
            cancel.Visible = showCancel;
            ok.Visible = true;   // o botão vem escondido no GameUI.UID (o jogo original o ligava por código)
            ok.Position = new Vector2(showCancel ? box.Size.X / 2 - 95 : box.Size.X / 2 - ok.Size.X / 2, box.Size.Y - 34);
            view.Show("INTER_MESBOX_01_INPUTGROUP", number);
            group.Visible = true;
            box.Visible = true;
            if (number && input != null) { input.Text = ""; input.CallDeferred(Control.MethodName.GrabFocus); }
        }

        public bool IsOpen => box != null && box.Visible && group.Visible;
        public void Info(string t) { onOk = null; onNumber = null; Open(t, false, false); }
        public void Confirm(string t, System.Action yes) { onOk = yes; onNumber = null; Open(t, true, false); }
        public void Number(string t, System.Action<long> done) { onOk = null; onNumber = done; Open(t, true, true); }

        void Ok()
        {
            var a = onOk;
            var n = onNumber;
            long v = Num();
            Close();
            a?.Invoke();
            if (n != null && v > 0) n(v);
        }

        public void Close()
        {
            if (box == null) return;
            group.Visible = false;
            onOk = null;
            onNumber = null;
        }
    }
}
