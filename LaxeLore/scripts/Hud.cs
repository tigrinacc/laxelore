using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Interface do jogo com as janelas ORIGINAIS do LaxeLore (GameUI.UID → data/ui.json):
    /// retrato com HP/MP, alvo, barra de atalhos (1..0), menu, barra de EXP, minimapa, chat,
    /// conversa com NPC (modo NPC), sistema (Esc), informações/skills (C/K), inventário (I),
    /// loja, armazém, mestre de skills, mapa da região (M) e mapa de portos (navio).
    /// Só lê o estado do núcleo e manda comandos para a simulação.
    /// </summary>
    public partial class Hud : CanvasLayer
    {
        WorldView W;
        GameDb Db => W.Db;
        Simulation Sim => W.Sim;
        Character C => W.Sim.Player.C;

        Control root;
        OrigView ui, common;
        public MsgBox Msg;

        // janelas (nomes antigos mantidos para o resto do código e os testes)
        public Control InvWin, CharWin, SkillWin, NpcWin, ShopWin, MasterWin, TravelWin, SettingsWin, WarehouseWin, MapWin, SystemWin, HelpWin;
        Control mainChar, targetWin, quickWin, menuWin, expWin, miniWin, chatWin;
        readonly List<(Control c, Vector2 pos, bool stretch)> placed = new List<(Control, Vector2, bool)>();
        /// <summary>Relógio do jogo (PROJETO): ☀ de dia, ☾ de noite.</summary>
        public static string ClockText(float h)
        {
            int hh = (int)h, mm = (int)((h - hh) * 60);
            return $"{(h >= 6 && h < 19 ? "☀" : "☾")} {hh:00}:{mm:00}";
        }

        public MiniMapDraw Minimap;
        public NpcEntity OpenNpc;
        public bool ShopOpen => ShopWin.Visible;
        public bool WarehouseOpen => WarehouseWin.Visible;
        float t, areaT;

        public void Setup(WorldView w) { W = w; RichTip.Theme(); }

        public override void _Ready()
        {
            Layer = 10;
            OrigUiDb.Load();
            root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Name = "Root" };
            root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(root);
            ui = OrigView.Build("INTER_GAME_GROUP");
            root.AddChild(ui);
            common = OrigView.Build("INTER_LOADGROUP_COMMON");
            root.AddChild(common);
            common.Show("INTER_LOAD_GROUP", false);
            common.Show("INTER_MESSAGEBOX_GROUP", false);
            common.Show("INTER_TOOLTIP_GROUP", false);
            Msg = new MsgBox(common);
            foreach (var n in new[] { "INTER_GK_LOSE", "INTER_GK_WIN", "INTER_NOTICE_TEXT", "INTER_PICK_MOVE_ITEM_TEX", "INTER_HIDE_GROUP",
                                      "INTER_INFO_PAGE_GROUP", "INTER_PVPTIME_TEXT", "INTER_GAME_COMBOBOX", "INTER_EXP_TEXT" })
                ui.Show(n, false);
            ui.SetText("INTER_AREA_TEXT", "");
            foreach (var n in new[] { "INTER_OPTION_WINDOW", "INTER_AGING_WINDOW", "INTER_QUEST_WINDOW", "INTER_TRADE_WINDOW", "INTER_COUPON_WINDOW",
                                      "INTER_NPC_QUEST_WINDOW", "INTER_PARTY_QUICK_WINDOW", "INTER_COMMUNITY_WINDOW" })
                ui.Show(n, false);
            // janelas
            mainChar = ui.N("INTER_MAIN_CHAR_WINDOW");
            targetWin = ui.N("INTER_MAIN_NPC_WINDOW");
            quickWin = ui.N("INTER_QUICK_WINDOW");
            menuWin = ui.N("INTER_MENU_WINDOW");
            expWin = ui.N("INTER_EXP_GAGE_WINDOW");
            miniWin = ui.N("INTER_MINIMAP_WINDOW");
            chatWin = ui.N("INTER_CHAT_WINDOW");
            SystemWin = ui.N("INTER_SYSTEM_WINDOW");
            CharWin = SkillWin = ui.N("INTER_INFO_WINDOW");
            InvWin = ui.N("INTER_INVEN_WINDOW");
            ShopWin = ui.N("INTER_STORE_WINDOW");
            WarehouseWin = ui.N("INTER_WAREHOUSE_WINDOW");
            MasterWin = ui.N("INTER_SKILLMASTER_WINDOW");
            MapWin = ui.N("INTER_MAP_WINDOW");
            TravelWin = ui.N("INTER_PORTAL_WINDOW");
            HelpWin = ui.N("INTER_HELP_WINDOW");
            NpcWin = ui.N("INTER_NPC_MODE_GROUP");
            foreach (var w in new[] { SystemWin, CharWin, InvWin, ShopWin, WarehouseWin, MasterWin, MapWin, TravelWin, HelpWin, NpcWin, targetWin })
                if (w != null) w.Visible = false;
            foreach (var w in new[] { mainChar, quickWin, menuWin, expWin, miniWin, chatWin })
                if (w != null) w.Visible = true;

            BuildMainChar();
            BuildTarget();
            BuildQuick();
            BuildMenu();
            BuildExp();
            BuildMinimap();
            BuildChat();
            BuildSystem();
            BuildInfo();
            BuildInventory();
            BuildStore();
            BuildWarehouse();
            BuildMaster();
            BuildMap();
            BuildPortal();
            BuildNpcMode();
            BuildQuests();
            BuildCraft();
            BuildAging();
            BuildZones();
            BuildAdviser();
            BuildOnline();
            BuildPvp();
            BuildWear();
            BuildGauge();
            BuildBuffs();
            BuildSkillTree();
            BuildWarpMemory();
            BuildDisguiseTab();
            CallDeferred(nameof(DraggableWindows));
            BuildSettings();
            BuildHelp();
            WireCloseButtons();
            WireDrag();

            foreach (var w in ui.All("INTER_WINDOW_GROUP").SelectMany(g => g.GetChildren().OfType<Control>()))
                Place(w, w == expWin);
            Place(NpcWin, true);
            Place(ui.N("INTER_AREA_TEXT"), false);
            GetViewport().SizeChanged += Layout;
            Layout();
        }

        // ================================================================ posicionamento
        /// <summary>A interface original é de 1024×768: o que está do lado direito acompanha a borda
        /// direita em telas largas; a barra de EXP e o modo NPC esticam na largura.</summary>
        void Place(Control c, bool stretch)
        {
            if (c == null) return;
            placed.Add((c, c.Position, stretch));
        }

        const float EdgeMargin = 8;
        /// <summary>Janelas centradas no original (barra de coleta): ficam no meio da tela também em telas largas.</summary>
        readonly HashSet<Control> Centered = new HashSet<Control>();

        void Layout()
        {
            var vs = root.GetViewportRect().Size;
            float dx = Mathf.Max(0, vs.X - 1024), dy = Mathf.Max(0, vs.Y - 768);
            foreach (var (c, pos, stretch) in placed)
            {
                if (!IsInstanceValid(c)) continue;
                if (stretch)
                {
                    c.Scale = new Vector2(vs.X / 1024f, 1);
                    c.Position = new Vector2(0, pos.Y + dy);
                    continue;
                }
                var size = c.Size;
                float x = pos.X + (Centered.Contains(c) ? dx / 2 : pos.X + size.X / 2 > 512 ? dx : 0);
                float y = pos.Y + (pos.Y + size.Y / 2 > 384 ? dy : 0);
                // as artes originais encostam na borda (retrato, alvo, minimapa): deixa uma margem
                // para nada ficar cortado pela moldura da janela ou pelo monitor
                if (pos.Y <= 0) y += EdgeMargin;
                if (pos.X <= 0 && pos.Y < 384) x += EdgeMargin;
                if (pos.X + size.X >= 1020 && pos.Y < 384) x -= EdgeMargin;
                c.Position = new Vector2(x, y);
            }
        }

        void WireCloseButtons()
        {
            var pairs = new (string btn, Control win)[]
            {
                ("INTER_INVEN_EXIT_BUTTON", InvWin), ("INTER_CHARINFO_EXIT_BUTTON", CharWin), ("INTER_STORE_EXIT_BUTTON", ShopWin),
                ("INTER_WARE_EXIT_BUTTON", WarehouseWin), ("INTER_SKILLMASTER_EXIT_BUTTON", MasterWin), ("INTER_MAP_WINDOW_EXT_BUTTON", MapWin),
                ("INTER_PORTAL_WINDOW_EXT_BUTTON", TravelWin), ("INTER_SYSTEM_EXIT_BUTTON", SystemWin), ("INTER_HELP_EXIT_BUTTON", HelpWin),
            };
            foreach (var (b, w) in pairs)
                foreach (var btn in ui.All(b).OfType<BaseButton>())
                    btn.Pressed += () => { w.Visible = false; AfterWindowChange(); };
            foreach (var n in new[] { "INTER_INVEN_HELP_BUTTON", "INTER_CHARINFO_HELP_BUTTON", "INTER_STORE_HELP_BUTTON", "INTER_WARE_HELP_BUTTON",
                                      "INTER_SKILLMASTER_HELP_BUTTON", "INTER_SYSTEM_HELP_BUTTON" })
                ui.OnPress(n, () => Toggle(HelpWin));
        }

        /// <summary>Janelas arrastáveis pela parte de fundo (grupos *_DRAG_GROUP do original).</summary>
        /// <summary>
        /// Qualquer janela arrasta pela faixa de cima (título, 30 px), além das que já têm o grupo de arrasto do
        /// original. Chamado depois de todas as janelas existirem.
        /// </summary>
        public void MakeDraggable(Control win, float band = 30)
        {
            if (win == null || win.HasMeta("drag")) return;
            win.SetMeta("drag", true);
            if (win.MouseFilter == Control.MouseFilterEnum.Ignore) win.MouseFilter = Control.MouseFilterEnum.Pass;
            bool dragging = false;
            win.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
                {
                    if (mb.Pressed && mb.Position.Y <= band) { dragging = true; win.MoveToFront(); win.AcceptEvent(); }
                    else if (!mb.Pressed) dragging = false;
                }
                else if (e is InputEventMouseMotion mm && dragging)
                {
                    var vs = win.GetViewportRect().Size;
                    var np = win.Position + mm.Relative;
                    // não deixa a janela sair inteira da tela
                    np.X = Mathf.Clamp(np.X, -win.Size.X + 60, vs.X - 60);
                    np.Y = Mathf.Clamp(np.Y, 0, vs.Y - 30);
                    win.Position = np;
                    win.AcceptEvent();
                }
            };
        }

        public void DraggableWindows()
        {
            foreach (var w in new[] { InvWin, CharWin, ShopWin, MasterWin, TravelWin, SettingsWin, WarehouseWin, MapWin, SystemWin, HelpWin,
                                      QuestWin, NpcQuestWin, CraftWin, AgingWin, AgingResWin, ZonesWin, TreeWin, tradeWin, commWin })
                MakeDraggable(w);
        }

        void WireDrag()
        {
            foreach (var kv in ui.Named.Where(k => k.Key.EndsWith("_DRAG_GROUP")))
                foreach (var g in kv.Value)
                {
                    var win = g.GetParent<Control>();
                    if (win == null) continue;
                    g.MouseFilter = Control.MouseFilterEnum.Stop;
                    bool dragging = false;
                    g.GuiInput += e =>
                    {
                        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left) { dragging = mb.Pressed; if (mb.Pressed) win.MoveToFront(); }
                        else if (e is InputEventMouseMotion mm && dragging) win.Position += mm.Relative;
                    };
                }
        }

        public void Toggle(Control w)
        {
            if (w == null) return;
            if (w == SettingsWin) { w.Visible = !w.Visible; return; }
            bool show = !w.Visible;
            if (w == CharWin && show) InfoTab(0);
            w.Visible = show;
            if (show) w.MoveToFront();
            if (w == InvWin || w == CharWin) RefreshInventory();
            if (w == MapWin && show) RefreshMap();
            AfterWindowChange();
        }

        /// <summary>K abre direto a aba de skills.</summary>
        /// <summary>Abre uma aba da lista de skills (0 comuns/passivas, 1..5).</summary>
        public void OpenSkillTab(int k) => infoSkills?.Open(k);

        public void ToggleSkills()
        {
            if (CharWin.Visible && infoTab == 1) { CharWin.Visible = false; return; }
            CharWin.Visible = true;
            CharWin.MoveToFront();
            InfoTab(1);
        }

        void AfterWindowChange()
        {
            if (!ShopWin.Visible && !WarehouseWin.Visible && !MasterWin.Visible && !TravelWin.Visible && !NpcWin.Visible && !CraftOpen && !AgingOpen) OpenNpc = null;
            if (InvWin.Visible) RefreshInventory();
        }

        public bool MouseOverUi()
        {
            var mp = root.GetViewport().GetMousePosition();
            var hover = root.GetViewport().GuiGetHoveredControl();
            if (hover != null && hover.MouseFilter != Control.MouseFilterEnum.Ignore && hover.IsVisibleInTree()) return true;
            foreach (var w in new[] { InvWin, CharWin, NpcWin, ShopWin, MasterWin, TravelWin, SettingsWin, WarehouseWin, MapWin, SystemWin, HelpWin, QuestWin, NpcQuestWin, CraftWin, AgingWin, AgingResWin, ZonesWin, tradeWin, commWin, askWin, playerMenu, TreeWin })
                if (w != null && w.Visible && w.GetGlobalRect().HasPoint(mp) && w != NpcWin) return true;
            return false;
        }

        public void CloseAll()
        {
            if (Msg.IsOpen) { Msg.Close(); return; }
            CloseNpcWindows();
            foreach (var w in new[] { InvWin, CharWin, SettingsWin, MapWin, SystemWin, HelpWin, QuestWin, TreeWin, WarpWin, combWin, pvpReqWin, pkItemWin }) if (w != null) w.Visible = false;
        }

        // ================================================================ retrato (HP/MP)
        UiGauge hpG, mpG;
        SubViewport faceVp;
        CharacterView faceView;
        Node3D faceRoot;

        void BuildMainChar()
        {
            hpG = ui.N<UiGauge>("INTER_MAIN_CHAR_HP_GAGE");
            mpG = ui.N<UiGauge>("INTER_MAIN_CHAR_MANA_GAGE");
            ui.Show("INTER_MAIN_CHAR_HP_TEXT", true);
            ui.Show("INTER_MAIN_CHAR_MP_TEXT", true);
            foreach (var n in new[] { "INTER_MAIN_CHAR_HP_TEXT", "INTER_MAIN_CHAR_MP_TEXT" })
                foreach (var l in ui.All(n).OfType<Label>()) { l.AddThemeFontSizeOverride("font_size", 9); l.Size = new Vector2(l.Size.X, 10); l.Position += new Vector2(0, -1); }
            // rosto do personagem, desenhado ao vivo dentro da máscara redonda original
            var mask = ui.N("INTER_MAIN_CHAR_MASK_IMAGE");
            if (mask == null) return;
            faceVp = new SubViewport { Size = new Vector2I(96, 96), TransparentBg = true, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            mask.AddChild(faceVp);
            faceRoot = new Node3D();
            faceVp.AddChild(faceRoot);
            var cam = new Camera3D { Fov = 22, Current = true };
            faceVp.AddChild(cam);
            cam.Position = new Vector3(0, 1.5f, 1.6f);
            cam.LookAt(new Vector3(0, 1.45f, 0));
            faceVp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, 20, 0), LightEnergy = 1.1f });
            faceVp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.6f, 0.6f, 0.62f) } });
            // a máscara original tem uma "ponta" embaixo/à direita (fica sob a moldura no jogo original);
            // aqui o rosto é desenhado por cima, então recortamos também por um círculo dentro do aro
            var shader = new Shader { Code = "shader_type canvas_item; uniform sampler2D mask_tex; void fragment(){ vec4 c = texture(TEXTURE, UV); float d = distance(UV, vec2(0.5, 0.5)); c.a *= texture(mask_tex, UV).a * (1.0 - smoothstep(0.44, 0.47, d)); COLOR = c; }" };
            var mat = new ShaderMaterial { Shader = shader };
            mat.SetShaderParameter("mask_tex", OrigUiDb.Tex("window_facemask.tga"));
            var tr = new TextureRect { Texture = faceVp.GetTexture(), Size = mask.Size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore };
            mask.AddChild(tr);
            // ocupa exatamente a máscara (antes ficava 96×96 a partir do canto e vazava para baixo/direita)
            tr.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            RefreshFace();
        }

        void RefreshFace()
        {
            if (faceRoot == null || Sim?.Player == null) return;
            if (faceView == null) { faceView = new CharacterView(); faceRoot.AddChild(faceView); }
            faceView.Build(Db, C);
            faceView.Sync(IntroStage.IdleOf(Db, C), 1, true, 7 + C.Equip.Count);
            // centraliza na cabeça (o osso muda de altura entre homem e mulher)
            var sk = ModelKit.Skeleton(faceView.Model);
            var cam = faceVp.GetCamera3D();
            if (sk != null && cam != null)
            {
                int hb = sk.FindBone("Bip01 Head");
                if (hb >= 0)
                {
                    var head = (sk.GlobalTransform * sk.GetBoneGlobalPose(hb)).Origin;
                    cam.Position = head + new Vector3(0, 0.06f, 1.5f);
                    cam.LookAt(head + new Vector3(0, 0.04f, 0));
                }
            }
        }

        // ================================================================ alvo
        UiGauge tHp, tMp;
        void BuildTarget()
        {
            // PROJETO: o alvo fica um pouco à direita; no lugar original o arco da moldura tampava o fim das barras do
            // personagem e os 5 botões da barra de combate ficavam por baixo do retrato do alvo
            if (targetWin != null) targetWin.Position += new Vector2(112, 0);
            tHp = ui.N<UiGauge>("INTER_MAIN_NPC_HP_GAGE");
            tMp = ui.N<UiGauge>("INTER_MAIN_NPC_MANA_GAGE");
            ui.Show("INTER_MAIN_NPC_HP_TEXT", true);
            foreach (var l in ui.All("INTER_MAIN_NPC_HP_TEXT").OfType<Label>()) { l.AddThemeFontSizeOverride("font_size", 9); l.Size = new Vector2(l.Size.X, 10); l.Position += new Vector2(0, -1); }
            ui.Show("INTER_MAIN_NPC_MANA_GAGE", false);
            ui.Show("INTER_MAIN_NPC_MP_TEXT", false);
        }

        public void ShowTarget(string name, float v, float max, int level = 0)
        {
            targetWin.Visible = !NpcWin.Visible;   // na conversa a tela fica limpa
            ui.SetText("INTER_MAIN_NPC_NAME", name);
            ui.SetText("INTER_MAIN_NPC_LEVEL", level > 0 ? level.ToString() : "");
            ui.SetText("INTER_MAIN_NPC_HP_TEXT", $"{v:0}/{max:0}");
            if (tHp != null) tHp.Value = max > 0 ? v / max : 0;
        }

        public void HideTarget() { if (targetWin != null) targetWin.Visible = false; }

        // ================================================================ barra de atalhos (1..0)
        readonly List<UiSlot> hot = new List<UiSlot>();
        OrigView extraBar;
        public bool HotbarExpanded { get; private set; }

        /// <summary>PROJETO: 2ª fileira de atalhos em cima da barra (abre e fecha pela seta ▲ ao lado da barra; teclas F1..F9).</summary>
        public void ToggleHotbar()
        {
            HotbarExpanded = !HotbarExpanded;
            if (extraBar != null) extraBar.Visible = HotbarExpanded;
            if (ui.N<UiButton>("INTER_QUICK_HOR_PREV_BUTTON") is UiButton up)
                up.TooltipText = HotbarExpanded ? "Recolher a 2ª barra de atalhos" : "Abrir a 2ª barra de atalhos\nTeclas: F1..F9 (troque em Opções → Atalhos)";
            RefreshHotbar();
        }

        void BuildQuick()
        {
            foreach (var n in new[] { "INTER_QUICK_VER_GROUP", "INTER_QUICK_HOR_EXIT_BUTTON", "INTER_QUICK_HOR_TOGGLE_BUTTON", "INTER_QUICK_HOR_NEXT_BUTTON" })
                ui.Show(n, false);
            ui.Show("INTER_QUICK_HOR_PREV_BUTTON", true);
            ui.OnPress("INTER_QUICK_HOR_PREV_BUTTON", ToggleHotbar);
            if (ui.N<UiButton>("INTER_QUICK_HOR_PREV_BUTTON") is UiButton up0) up0.TooltipText = "Abrir a 2ª barra de atalhos\nTeclas: F1..F9 (troque em Opções → Atalhos)";
            // a 2ª fileira é uma cópia da barra original, logo acima dela
            var bar = ui.N("INTER_QUICK_WINDOW");
            if (bar != null)
            {
                extraBar = OrigView.Build("INTER_QUICK_WINDOW");
                extraBar.Visible = false;
                bar.AddChild(extraBar);
                foreach (var c in extraBar.GetChildren().OfType<Control>()) c.Position = Vector2.Zero;
                extraBar.Position = new Vector2(0, -43);
                foreach (var n in new[] { "INTER_QUICK_VER_GROUP", "INTER_QUICK_HOR_EXIT_BUTTON", "INTER_QUICK_HOR_TOGGLE_BUTTON", "INTER_QUICK_HOR_PREV_BUTTON", "INTER_QUICK_HOR_NEXT_BUTTON" })
                    extraBar.Show(n, false);
            }
            for (int i = 0; i < Character.HotbarSize; i++)
            {
                var s = i < 10 ? ui.N<UiSlot>($"INTER_QUICK_HOR_SLOT_00{i}") : extraBar?.N<UiSlot>($"INTER_QUICK_HOR_SLOT_00{i - 10}");
                if (s == null) continue;
                int k = i;
                s.Badge = "";
                s.LeftClick += _ => W.UseHotbar(k);
                s.RightClick += _ => { C.Hotbar[k] = ""; RefreshHotbar(); };
                s.DragPayload = () => string.IsNullOrEmpty(C.Hotbar[k]) ? null : "hot:" + k;
                s.Accepts = d => d.StartsWith("skill:") || d.StartsWith("hot:") || (d.StartsWith("inv:") && InvItem(d)?.IsPotion == true);
                s.Dropped = d => DropOnHotbar(k, d);
                var key = new Label { Name = "Key", Text = KeyBinds.Short(KeyBinds.Hotbar[k]), Position = new Vector2(1, -2), MouseFilter = Control.MouseFilterEnum.Ignore };
                key.AddThemeFontSizeOverride("font_size", 10);
                key.AddThemeColorOverride("font_color", UiKit.Gold);
                key.AddThemeColorOverride("font_outline_color", Colors.Black);
                key.AddThemeConstantOverride("outline_size", 3);
                s.AddChild(key);
                hot.Add(s);
            }
        }

        ItemDef InvItem(string payload)
        {
            int i = int.Parse(payload.Substring(4));
            return i >= 0 && i < C.Inventory.Count ? Db.Item(C.Inventory[i]) : null;
        }

        void DropOnHotbar(int k, string d)
        {
            if (d.StartsWith("hot:"))
            {
                int j = int.Parse(d.Substring(4));
                (C.Hotbar[k], C.Hotbar[j]) = (C.Hotbar[j], C.Hotbar[k]);
            }
            else if (d.StartsWith("skill:"))
            {
                int id = int.Parse(d.Substring(6));
                if (!C.Skills.TryGetValue(id, out int lv) || lv <= 0) { Log("Aprenda a skill no mestre antes de usar."); return; }
                if (Db.Skills[id].IsPassive) { Log("Skills passivas funcionam sozinhas."); return; }
                for (int i = 0; i < C.Hotbar.Length; i++) if (C.Hotbar[i] == d) C.Hotbar[i] = "";
                C.Hotbar[k] = d;
            }
            else if (d.StartsWith("inv:") && InvItem(d) is ItemDef it)
                C.Hotbar[k] = "item:" + it.Id;
            RefreshHotbar();
        }

        public void RefreshHotbar()
        {
            if (Sim?.Player == null) return;
            for (int i = 0; i < hot.Count; i++)
            {
                var s = hot[i];
                string h = C.Hotbar[i] ?? "";
                s.Icon = null; s.Badge = ""; s.Dim = false;
                s.TooltipText = $"Atalho {KeyBinds.Long(KeyBinds.Hotbar[i])} (vazio)\nArraste uma skill (K) ou uma poção (I) para cá.";
                if (s.GetNodeOrNull<Label>("Key") is Label kl) kl.Text = KeyBinds.Short(KeyBinds.Hotbar[i]);
                if (h.StartsWith("skill:") && Db.Skills.TryGetValue(int.Parse(h.Substring(6)), out var sk))
                {
                    C.Skills.TryGetValue(sk.Id, out int lv);
                    s.Icon = UiKit.SkillIcon(sk);
                    // sem a arma (ou o escudo) que a skill pede: o ícone fica apagado em vermelho
                    var shItem = C.Shield(Db);
                    s.Dim = sk.Is2008 ? !Formulas.WeaponOk(sk.WeaponMask, C.Weapon(Db), shItem) : Formulas.Weapon2007(sk, C.Weapon(Db), shItem) != "";
                    s.TooltipText = UiKit.SkillTooltip(sk, Mathf.Max(1, lv)) + UiKit.Hint("(botão direito: tirar)");
                }
                else if (h.StartsWith("item:") && Db.Item(h.Substring(5)) is ItemDef it)
                {
                    s.Icon = UiKit.ItemIcon(it);
                    int n = C.Inventory.Count(x => x == it.Id);
                    s.Badge = n.ToString();
                    s.Dim = n == 0;
                    s.TooltipText = $"{it.Name} ({n})\n(botão direito: tirar)";
                }
                s.QueueRedraw();
            }
        }

        void UpdateCooldowns()
        {
            var p = Sim.Player;
            for (int i = 0; i < hot.Count; i++)
            {
                string h = C.Hotbar[i] ?? "";
                float f = 0;
                if (h.StartsWith("skill:") && Db.Skills.TryGetValue(int.Parse(h.Substring(6)), out var sk) && p.Cooldowns.TryGetValue(sk.Id, out float cd) && cd > 0)
                {
                    C.Skills.TryGetValue(sk.Id, out int lv);
                    float total = Mathf.Max(0.1f, sk.At(Mathf.Max(1, lv)).Cooldown);
                    f = Mathf.Clamp(cd / total, 0, 1);
                }
                if (Mathf.Abs(hot[i].Cooldown - f) > 0.001f) { hot[i].Cooldown = f; hot[i].QueueRedraw(); }
            }
        }

        // ================================================================ menu
        void BuildMenu()
        {
            ui.OnPress("INTER_MENU_CLOSE_BUTTON", () => { ui.Show("INTER_MENU_OPEN_GROUP", false); ui.Show("INTER_MENU_CLOSE_GROUP", true); });
            ui.OnPress("INTER_MENU_OPEN_BUTTON", () => { ui.Show("INTER_MENU_OPEN_GROUP", true); ui.Show("INTER_MENU_CLOSE_GROUP", false); });
            ui.Show("INTER_MENU_CLOSE_GROUP", false);
            var over = ui.N("INTER_MENU_ICON_OVER_GROUP")?.GetChildren().OfType<Control>().OrderBy(c => c.Position.X).ToList() ?? new List<Control>();
            foreach (var o in over) o.Visible = false;
            System.Action[] acts =
            {
                () => Toggle(CharWin), () => Toggle(InvWin), ToggleCommunity,
                ToggleQuests, () => Toggle(SystemWin), () => Toggle(HelpWin),
            };
            // o 4º ícone do original (rolos de papel) é o diário de quests
            string[] tips = { "Personagem ( C )", "Inventário ( I )", "Comunidade ( P )", "Quests ( L )", "Sistema ( Esc )", "Ajuda" };
            for (int i = 0; i < 6; i++)
            {
                var b = ui.N<BaseButton>($"INTER_MENU_BUTTON_00{i + 1}");
                if (b == null) continue;
                int k = i;
                // os 6 botões vêm invisíveis no GameUI.UID (o desenho é dos ícones atrás): escondidos não recebem clique
                b.Visible = true;
                b.TooltipText = tips[i];
                var label = b.GetChildren().OfType<Label>().FirstOrDefault();
                if (label != null) { label.Text = tips[i]; label.Visible = false; }
                b.Pressed += acts[k];
                b.MouseEntered += () => { if (k < over.Count) over[k].Visible = true; if (label != null) label.Visible = true; };
                b.MouseExited += () => { if (k < over.Count) over[k].Visible = false; if (label != null) label.Visible = false; };
            }
        }

        // ================================================================ EXP
        Control expClip;
        Label expText;
        /// <summary>
        /// Barra de EXP: no GameUI.UID a 3ª peça vem cortada em 13 px (prévia do editor) e o grupo "fundo da barra"
        /// (verde-escuro) ficava sempre aceso, então a barra aparecia com buracos e cheia de verde à toa.
        /// Monta com as artes inteiras: fundo marrom (window_exp_default01..04) e o verde (window_exp_gage01..04)
        /// recortado pela porcentagem. O texto fica fora da escala para não esticar quando a janela é mais larga que 1024.
        /// </summary>
        void BuildExp()
        {
            if (expWin == null) return;
            foreach (var ch in expWin.GetChildren().OfType<Control>().ToList()) { expWin.RemoveChild(ch); ch.QueueFree(); }
            TextureRect Art(string f, int i) => new TextureRect
            {
                Texture = OrigUiDb.Tex(f), Position = new Vector2(256 * i, 0), Size = new Vector2(256, 16),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            for (int i = 0; i < 4; i++) expWin.AddChild(Art($"window_exp_default0{i + 1}.tga", i));
            expClip = new Control { ClipContents = true, Size = new Vector2(0, 16), MouseFilter = Control.MouseFilterEnum.Ignore };
            for (int i = 0; i < 4; i++) expClip.AddChild(Art($"window_exp_gage0{i + 1}.tga", i));
            expWin.AddChild(expClip);
            expText = new Label { Position = new Vector2(0, 1), Size = new Vector2(1024, 14), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            expText.AddThemeFontOverride("font", OrigView.UiFont);
            expText.AddThemeFontSizeOverride("font_size", 11);
            expText.AddThemeColorOverride("font_color", new Color(1f, 0.95f, 0.8f));
            expText.AddThemeColorOverride("font_outline_color", Colors.Black);
            expText.AddThemeConstantOverride("outline_size", 4);
            expWin.AddChild(expText);
        }

        void SetExp(long exp, long need, bool max)
        {
            float f = max ? 1 : Mathf.Clamp((float)exp / Mathf.Max(1, need), 0, 1);
            // a arte tem as pontas em 4..1020: o verde começa e termina dentro da moldura
            if (expClip != null) expClip.Size = new Vector2(f >= 1 ? 1024 : 4 + 1016 * f, 16);
            if (expText != null)
            {
                float sx = expWin.Scale.X > 0 ? expWin.Scale.X : 1;
                expText.Scale = new Vector2(1 / sx, 1);
                expText.Size = new Vector2(1024 * sx, 14);
                expText.Text = max ? "EXP  nível máximo" : $"EXP  {exp:N0} / {need:N0}   ({f * 100:0.00}%)".Replace(',', '.');
            }
        }

        // ================================================================ minimapa
        bool miniOpen = true;
        void BuildMinimap()
        {
            var mask = ui.N("INTER_MINIMAP_MASK_IMAGE");
            ui.Show("INTER_MINIMAP_PLAYER", false);
            if (mask != null)
            {
                Minimap = new MiniMapDraw { W = W, Size = mask.Size, Name = "MiniMapDraw" };
                mask.AddChild(Minimap);
            }
            ui.SetText("INTER_MINIMAP_TITLE", Sim.Map.Name);
            ui.OnPress("INTER_MINIMAP_PLUS", () => Minimap?.Zoom(-1));
            ui.OnPress("INTER_MINIMAP_MINUS", () => Minimap?.Zoom(+1));
            ui.OnPress("INTER_MINIMAP_CLOSE", () => SetMini(false));
            ui.OnPress("INTER_MINIMAP_OPEN", () => SetMini(true));
            ui.OnPress("INTER_MINIMAP_MAP_TOGGLE_BUTTON", ToggleMap);
            foreach (var l in ui.All("INTER_NEW_TEXT").OfType<Label>().Where(l => l.GetParent()?.Name.ToString().StartsWith("INTER_MINIMAP_MAP_TOGGLE_BUTTON") == true))
                l.Visible = false;
            SetMini(true);
        }

        void SetMini(bool open)
        {
            miniOpen = open;
            ui.Show("INTER_MINIMAP_BOTTOM_GROUP", open);
            ui.Show("INTER_MINIMAP_TOP_GROUP", !open);
        }

        public void ToggleMinimap() => SetMini(!miniOpen);

        // ================================================================ chat
        readonly List<(string text, string kind, Color color)> chat = new List<(string, string, Color)>();
        VBoxContainer chatLines;
        int chatTab, chatScroll;
        LineEdit chatEdit;
        static readonly string[] ChatTabs = { "INTER_GAME_CHAT_TAB01", "INTER_GAME_CHAT_TAB02", "INTER_GAME_CHAT_TAB03", "INTER_GAME_CHAT_TAB04", "INTER_GAME_CHAT_TAB05", "INTER_GAME_CHAT_TAB06" };

        void BuildChat()
        {
            var list = ui.N("INTER_CHAT_LIST_CONTROL");
            if (list != null)
            {
                // área de mensagens um pouco maior que a original (5 → 7 linhas)
                list.Position = new Vector2(list.Position.X, list.Position.Y - 34);
                list.Size = new Vector2(list.Size.X, list.Size.Y + 34);
                list.ClipContents = true;
                var back = new ColorRect { Color = new Color(0, 0, 0, 0.35f), Size = list.Size, MouseFilter = Control.MouseFilterEnum.Ignore, ShowBehindParent = true };
                list.AddChild(back);
                list.MoveChild(back, 0);
                chatLines = new VBoxContainer { Position = new Vector2(4, 2), Size = new Vector2(list.Size.X - 24, list.Size.Y - 4), MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
                chatLines.AddThemeConstantOverride("separation", 0);
                list.AddChild(chatLines);
                // roda do mouse rola o chat
                list.MouseFilter = Control.MouseFilterEnum.Stop;
                list.GuiInput += ev =>
                {
                    if (ev is InputEventMouseButton mb && mb.Pressed)
                    {
                        if (mb.ButtonIndex == MouseButton.WheelUp) { chatScroll++; RefreshChat(); list.AcceptEvent(); }
                        else if (mb.ButtonIndex == MouseButton.WheelDown) { chatScroll = Mathf.Max(0, chatScroll - 1); RefreshChat(); list.AcceptEvent(); }
                    }
                };
                var drag = ui.N("INTER_CHAT_DRAG_BUTTON");
                if (drag != null) drag.Visible = false;
                var bar = ui.N("INTER_CHAT_SCROLL_BAR");
                if (bar != null) bar.Visible = false;
                var down = ui.N("INTER_CHAT_SCROLL_DOWN_BUTTON");
                if (down != null) down.Position = new Vector2(list.Size.X - 16, list.Size.Y - 16);
                var up = ui.N("INTER_CHAT_SCROLL_UP_BUTTON");
                if (up != null) up.Position = new Vector2(list.Size.X - 16, 0);
            }
            ui.OnPress("INTER_CHAT_SCROLL_UP_BUTTON", () => { chatScroll++; RefreshChat(); });
            ui.OnPress("INTER_CHAT_SCROLL_DOWN_BUTTON", () => { chatScroll = Mathf.Max(0, chatScroll - 1); RefreshChat(); });
            int[] sids = { 477, 473, 433, 504, 502, 480 };
            for (int i = 0; i < ChatTabs.Length; i++)
            {
                int k = i;
                var b = ui.N<BaseButton>(ChatTabs[i]);
                if (b == null) continue;
                foreach (var l in b.GetChildren().OfType<Label>())
                {
                    // o texto ocupa a aba inteira e fica centrado nos dois sentidos (o original tem 53×20 numa aba de 19)
                    l.Text = OrigUiDb.Text(sids[i]);
                    l.Position = Vector2.Zero;
                    l.Size = b.Size;
                    l.HorizontalAlignment = HorizontalAlignment.Center;
                    l.VerticalAlignment = VerticalAlignment.Center;
                    l.ClipText = false;
                    l.AutowrapMode = TextServer.AutowrapMode.Off;
                    l.AddThemeFontSizeOverride("font_size", 11);
                    l.AddThemeConstantOverride("line_spacing", 0);
                }
                b.Pressed += () => { chatTab = k; chatScroll = 0; RefreshChat(); };
            }
            ui.Show("INTER_CHAT_WINDOW_HELP_BUTTON", false);
            ui.Show("INTER_CHAT_WINDOW_OPTION_BUTTON", false);
            ui.Show("INTER_CHAT_LANGUAGE_IMAGE02", false);
            ui.SetText("INTER_CHAT_LANGUAGE_TEXT01", "");
            chatEdit = ui.N<LineEdit>("INTER_CHAT_EDITBOX");
            if (chatEdit != null)
            {
                chatEdit.MaxLength = 80;
                chatEdit.PlaceholderText = "Enter: conversar";
                chatEdit.TextSubmitted += SendChat;
            }
            RefreshChat();
        }

        void SendChat(string text)
        {
            text = text.Trim();
            chatEdit.Text = "";
            chatEdit.ReleaseFocus();
            if (text == "") return;
            if (SendChatOnline(text)) return;
            if (text.StartsWith("/"))
            {
                // comandos de GM (lista: /ajuda)
                AddChat(text, "sys", new Color(1f, 0.8f, 0.3f));
                foreach (var l in Sim.CmdGm(text)) AddChat(l, "sys", new Color(1f, 0.92f, 0.55f));
                RefreshHotbar(); RefreshInventory(); RefreshFace();
                if (CharWin.Visible) RefreshInfo();
                return;
            }
            AddChat($"{C.Name}: {text}", "chat", new Color(1, 1, 1));
            W.Bubble(Sim.Player.Id, text);
        }

        public bool ChatFocused => chatEdit != null && chatEdit.HasFocus();

        public void Log(string text)
        {
            string kind = text.Contains("EXP") || text.Contains("dano") || text.Contains("Derrotou") || text.Contains("derrot") || text.Contains("errou") ? "combat" : "sys";
            AddChat(text, kind, kind == "combat" ? new Color(1f, 0.85f, 0.55f) : new Color(0.75f, 0.88f, 1f));
        }

        void AddChat(string text, string kind, Color color)
        {
            chat.Add((text, kind, color));
            if (chat.Count > 200) chat.RemoveAt(0);
            chatScroll = 0;
            RefreshChat();
        }

        void RefreshChat()
        {
            if (chatLines == null) return;
            for (int i = 0; i < ChatTabs.Length; i++)
                if (ui.N<BaseButton>(ChatTabs[i]) is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(i == chatTab); b.QueueRedraw(); }
            var lines = chat.Where(c => chatTab == 0 || (chatTab == 1 && c.kind != "combat") || (chatTab == 2 && c.kind == "whisper")
                                        || (chatTab == 3 && c.kind == "party") || (chatTab == 4 && c.kind == "clan") || (chatTab == 5 && c.kind == "combat")).ToList();
            int max = 7;
            chatScroll = Mathf.Clamp(chatScroll, 0, Mathf.Max(0, lines.Count - max));
            var show = lines.Skip(Mathf.Max(0, lines.Count - max - chatScroll)).Take(max).ToList();
            foreach (var c in chatLines.GetChildren()) c.QueueFree();
            foreach (var (text, _, color) in show)
            {
                var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true, CustomMinimumSize = new Vector2(chatLines.Size.X, 0) };
                l.AddThemeFontOverride("font", OrigView.UiFont);
                l.AddThemeFontSizeOverride("font_size", 11);
                l.AddThemeColorOverride("font_color", color);
                l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
                l.AddThemeConstantOverride("outline_size", 3);
                chatLines.AddChild(l);
            }
        }

        public override void _UnhandledInput(InputEvent e)
        {
            if (e is InputEventKey k && k.Pressed && !k.Echo && (k.Keycode == Key.Enter || k.Keycode == Key.KpEnter) && chatEdit != null)
            {
                chatEdit.GrabFocus();
                GetViewport().SetInputAsHandled();
            }
        }

        // ================================================================ sistema (Esc)
        void BuildSystem()
        {
            ui.OnPress("INTER_SYS_OPTION_BUTTON", () => { SystemWin.Visible = false; SettingsWin.Visible = true; });
            ui.OnPress("INTER_SYS_CONTINUE_BUTTON", () => SystemWin.Visible = false);
            ui.OnPress("INTER_SYS_SERVER_SELECT_BUTTON", () => { Game.I.FrontStart = "server"; W.Save(); Game.I.BackToMenu(); });
            ui.OnPress("INTER_SYS_CHAR_SELECT_BUTTON", () => { Game.I.FrontStart = "select"; W.Save(); Game.I.BackToMenu(); });
            ui.OnPress("INTER_SYS_FINISH_BUTTON", () => Msg.Confirm("Sair do jogo?", () => { W.Save(); GetTree().Quit(); }));
            ui.SetText("INTER_SYSTEM_TEXT", OrigUiDb.Text(456));
            ui.SetText("INTER_SYS_FINISH_TEXT", "Sair do jogo");
        }

        /// <summary>Esc: fecha o que estiver aberto; se não houver nada, abre o menu do sistema.</summary>
        public void Escape()
        {
            if (Msg.IsOpen) { Msg.Close(); return; }
            if (chatEdit != null && chatEdit.HasFocus()) { chatEdit.ReleaseFocus(); return; }
            bool any = NpcWin.Visible || ShopWin.Visible || WarehouseWin.Visible || MasterWin.Visible || TravelWin.Visible
                       || InvWin.Visible || CharWin.Visible || MapWin.Visible || SettingsWin.Visible || HelpWin.Visible || SystemWin.Visible
                       || (QuestWin?.Visible ?? false) || CraftOpen || AgingOpen || (WarpWin?.Visible ?? false) || (combWin?.Visible ?? false);
            if (any) CloseAll();
            else { SystemWin.Visible = true; SystemWin.MoveToFront(); }
        }

        // ================================================================ informações (C) e skills (K)
        int infoTab;
        static readonly string[] InfoAttr = { "STR", "CON", "AGI", "INT", "WIS" };
        static readonly string[] InfoAttrInput = { "INTER_INFO_CHAR_STR_INPUT", "INTER_INFO_CHAR_CON_INPUT", "INTER_INFO_CHAR_AGI_INPUT", "INTER_INFO_CHAR_INT_INPUT", "INTER_INFO_CHAR_WIS_INPUT" };
        UiGauge iHp, iMp, iExp;
        SkillAccordion infoSkills, masterSkills;

        void BuildInfo()
        {
            ui.SetText("INTER_INFO_TEXT", OrigUiDb.Text(482));
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                ui.OnPress($"INTER_INFO_TAB_0{i + 1}", () => InfoTab(k));
            }
            for (int a = 0; a < 5; a++)
            {
                int aa = a;
                ui.OnPress($"INTER_INFO_{InfoAttr[a]}_UP", () => { Sim.CmdAddPoint(aa); RefreshInfo(); });
                ui.Show($"INTER_INFO_{InfoAttr[a]}_DOWN", false);
            }
            ui.Show("INTER_INFO_CHAR_STAT_MINUS_INPUT", false);
            ui.Show("INTER_INFO_CHAR_EXP_NUM", false);
            iHp = ui.N<UiGauge>("INTER_INFO_HP_GAGE");
            iMp = ui.N<UiGauge>("INTER_INFO_MP_GAGE");
            iExp = ui.N<UiGauge>("INTER_INFO_EXP_GAGE");
            // nomes que o jogo original preenchia pelo código
            ui.SetText("INTER_INFO_CHAR_BATTLE_CLASS", "Título");
            ui.SetText("INTER_INFO_CHAR_CLAN002", "Vitórias");
            ui.SetText("INTER_INFO_PSY_DAMAGE", "Dano");
            ui.SetText("INTER_INFO_DIST_DAMAGE", "Alcance");
            ui.SetText("INTER_INFO_PSY_DEFENCE", "Defesa");
            ui.SetText("INTER_INFO_MAGIC_DAMAGE", "Acerto");
            ui.SetText("INTER_INFO_CRITICAL", "Crítico");
            ui.SetText("INTER_INFO_ATTACK_SPEED", "Vel.");
            ui.SetText("INTER_INFO_MOVE_SPEED", "Mov.");
            ui.SetText("INTER_INFO_CHAR_STAT", "Pontos");
            ui.SetText("INTER_SKILL_POINT_TEXT", "Ouro");
            infoSkills = new SkillAccordion(this, ui, "INTER_SKILL_TAB_", "INTER_SKILL_TYPE0{0}_SLOT0{1}", "INTER_SKILL_TYPE0{0}_NAME0{1}", "INTER_SKILL_TYPE0{0}_LEVEL0{1}", null, false);
            InfoTab(0);
        }

        void InfoTab(int k)
        {
            infoTab = k;
            for (int i = 0; i < 3; i++)
                if (ui.N<UiButton>($"INTER_INFO_TAB_0{i + 1}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(i == k); b.QueueRedraw(); }
            ui.Show("INTER_INFO_CHAR", k == 0);
            ui.Show("INTER_INFO_SKILL", k == 1);
            // fundo da aba: personagem (Window_Character) ou skills (Window_Cskill)
            ui.Show("INTER_CHARINFO_IMAGE01", k != 1);
            foreach (var img in CharWin.GetChildren().OfType<TextureRect>())
                if (OrigUiDb.Get((int)img.GetMeta("ui_id"))?.Img?.File == "window_cskill01.tga") img.Visible = k == 1;
            if (k == 2) Log("Fabricação ainda não existe (também não existia no original).");
            RefreshInfo();
        }

        void RefreshInfo()
        {
            if (CharWin == null || !CharWin.Visible) return;
            var p = Sim.Player;
            var s = p.Sheet;
            var cls = C.Class(Db);
            ui.SetText("INTER_INFO_CHAR_NAME", C.Name);
            ui.SetText("INTER_INFO_CHAR_LEVEL_INPUT", C.Level.ToString());
            ui.SetText("INTER_INFO_CHAR_CLASS_INPUT", ClassName(C.ClassId));
            ui.SetText("INTER_INFO_CHAR_CLAN_INPUT", "-");
            ui.SetText("INTER_INFO_CHAR_BATTLE_CLASS_INPUT", cls?.Tribe ?? "");
            ui.SetText("INTER_INFO_CHAR_BATTLE_POINT_INPUT", "0");
            ui.SetText("INTER_INFO_CHAR_CLAN_INPUT002", "-");
            ui.SetText("INTER_INFO_CHAR_HP_INPUT", $"{p.Hp:0}/{s.MaxHp:0}");
            ui.SetText("INTER_INFO_CHAR_MP_INPUT", $"{p.Mp:0}/{s.MaxMp:0}");
            long need = Db.ExpNeeded(C.Level);
            ui.SetText("INTER_INFO_CHAR_EXP_INPUT", $"{100.0 * C.Exp / Math.Max(1, need):0.00}%");
            if (iHp != null) iHp.Value = p.Hp / Math.Max(1, s.MaxHp);
            if (iMp != null) iMp.Value = p.Mp / Math.Max(1, s.MaxMp);
            if (iExp != null) iExp.Value = (float)C.Exp / Math.Max(1, need);
            for (int a = 0; a < 5; a++)
            {
                ui.SetText(InfoAttrInput[a], C.Attrs[a].ToString());
                ui.Show($"INTER_INFO_{InfoAttr[a]}_UP", C.Points > 0);
            }
            ui.SetText("INTER_INFO_CHAR_STAT_PLUS_INPUT", C.Points.ToString());
            // resistências dos anéis (ordem do ITEM_S: terra, água, fogo, vento)
            var resN = new[] { "INTER_INFO_RESIST_EARTH_INPUT", "INTER_INFO_RESIST_WATER_INPUT", "INTER_INFO_RESIST_FIRE_INPUT", "INTER_INFO_RESIST_WIND_INPUT" };
            for (int r = 0; r < 4; r++) ui.SetText(resN[r], $"{(s.Resist != null && r < s.Resist.Length ? s.Resist[r] : 0):0}");
            ui.SetText("INTER_INFO_PSY_DAMAGE_INPUT", $"{s.DmgMin:0} - {s.DmgMax:0}");
            ui.SetText("INTER_INFO_DIST_DAMAGE_INPUT", $"{s.Range:0.0} m");
            ui.SetText("INTER_INFO_PSY_DEFENCE_INPUT", $"{s.Defense:0}  abs. {s.Absorb:0}  bloq. {s.Block * 100:0}%");
            ui.SetText("INTER_INFO_MAGIC_DAMAGE_INPUT", $"{s.AttackRating:0}");
            ui.SetText("INTER_INFO_CRITICAL_INPUT", $"{s.Crit * 100:0.0}%");
            ui.SetText("INTER_INFO_ATTACK_SPEED_INPUT", $"{s.Speed * 10:0.0}");
            ui.SetText("INTER_INFO_MOVE_SPEED_INPUT", p.Running ? "corre" : "anda");
            ui.SetText("INTER_SKILL_POINT_INPUT_TEXT", Money(C.Gold));
            if (infoTab == 1) infoSkills.Refresh(C.AvailableSkills(Db).ToList(), false);
        }

        string ClassName(int id) => id >= 1 && id <= 8 ? OrigUiDb.Text(551 + id) : (Db.Classes.TryGetValue(id, out var c) ? c.Name : "");

        static string Money(long v) => v.ToString("#,0").Replace(",", ".");

        /// <summary>Lista de skills em sanfona do original (abas: comuns, 1ª..5ª camada; 6 por aba).</summary>
        public sealed class SkillAccordion
        {
            readonly Hud hud;
            readonly OrigView v;
            readonly string tabPrefix, slotFmt, nameFmt, levelFmt, upFmt;
            readonly bool master;
            int open;
            readonly List<UiButton> tabs = new List<UiButton>();
            List<SkillDef> list = new List<SkillDef>();

            public SkillAccordion(Hud hud, OrigView v, string tabPrefix, string slotFmt, string nameFmt, string levelFmt, string upFmt, bool master)
            {
                this.hud = hud; this.v = v; this.tabPrefix = tabPrefix; this.slotFmt = slotFmt; this.nameFmt = nameFmt; this.levelFmt = levelFmt; this.upFmt = upFmt; this.master = master;
                string[] titles = { "Skills comuns", "1ª camada", "2ª camada", "3ª camada", "4ª camada", "5ª camada" };
                for (int i = 0; i < 6; i++)
                {
                    var b = v.N<UiButton>($"{tabPrefix}00{i}");
                    if (b == null) continue;
                    int k = i;
                    tabs.Add(b);
                    // clicar de novo na aba aberta passa para a próxima página (6 skills por página)
                    b.Pressed += () => { page = open == k ? page + 1 : 0; open = k; chosen = true; Refresh(list, master); };
                    foreach (var l in b.FindChildren("*", "Label", true, false).OfType<Label>()) if (l.Name.ToString().Contains("TAB_TEXT")) l.Text = titles[i];
                }
            }

            /// <summary>Caixas (6) da aba k: imagem Box_Skill com o ícone, nome e nível.</summary>
            IEnumerable<(Control slot, Label name, Label level, BaseButton up, BaseButton down)> Boxes(int tab)
            {
                for (int j = 1; j <= 6; j++)
                {
                    Control slot; Label name, level; BaseButton up = null, down = null;
                    if (master)
                    {
                        string idx = (j - 1).ToString("000");
                        slot = v.N($"INTER_SKILLMASTER_SLOT_{idx}");
                        name = v.N<Label>($"INTER_SKILLMASTER_NAME_{idx}");
                        level = v.N<Label>($"INTER_SKILLMASTER_LEVEL_{idx}");
                        up = v.N<BaseButton>($"INTER_SKILLMASTER_UP_BUTTON_{idx}");
                        down = v.N<BaseButton>($"INTER_SKILLMASTER_DOWN_BUTTON_{idx}");
                        // a caixa 2 do original não tem o espaço do ícone com nome: cria um
                        if (slot == null && name != null)
                        {
                            slot = new Control { Position = new Vector2(7, 6), Size = new Vector2(32, 32) };
                            name.GetParent().AddChild(slot);
                            slot.Name = $"INTER_SKILLMASTER_SLOT_{idx}";
                            if (!v.Named.ContainsKey(slot.Name)) v.Named[slot.Name] = new List<Control> { slot };
                        }
                    }
                    else
                    {
                        slot = v.N(string.Format(slotFmt, tab, j));
                        name = v.N<Label>(string.Format(nameFmt, tab, j));
                        level = v.N<Label>(string.Format(levelFmt, tab, j));
                    }
                    yield return (slot, name, level, up, down);
                }
            }

            /// <summary>O mestre só tem caixas na 1ª aba; as skills da aba aberta usam essas caixas.</summary>
            bool chosen;
            int page;

            /// <summary>
            /// Aba de cada skill. 2007: 0 comuns (e as passivas de 2008), 1..5 camadas.
            /// Classes de 2008: 0 passivas, 1 skills de classe, 2 skills do 2º estágio.
            /// </summary>
            /// <summary>Abre a aba k (para testes e atalhos).</summary>
            public void Open(int k) { page = open == k ? page + 1 : 0; open = k; chosen = true; Refresh(list, master); }

            static int Group(SkillDef s) => s.Is2008 ? (s.IsPassive ? 0 : Math.Max(1, s.Tier)) : (s.Tier <= 0 || s.ClassId == 0 ? 0 : s.Tier);

            public void Refresh(List<SkillDef> skills, bool isMaster)
            {
                list = skills;
                bool is2008 = hud.C.Uses2008(hud.Db);
                string[] titles = is2008
                    ? new[] { "Passivas", "Skills de classe", "2º estágio", "3º estágio", "4º estágio", "5º estágio" }
                    : new[] { "Skills comuns", "1ª camada", "2ª camada", "3ª camada", "4ª camada", "5ª camada" };
                for (int i = 0; i < tabs.Count; i++)
                {
                    int cnt = skills.Count(x => Group(x) == i);
                    int pages = Math.Max(1, (cnt + 5) / 6);
                    foreach (var l in tabs[i].FindChildren("*", "Label", true, false).OfType<Label>())
                        if (l.Name.ToString().Contains("TAB_TEXT"))
                            l.Text = titles[i] + (pages > 1 ? $"  ({(i == open ? page % pages + 1 : 1)}/{pages})" : "");
                    tabs[i].Visible = titles[i] != "";
                }
                if (!chosen)
                {
                    // abre a primeira aba que tem skills de classe (senão a primeira com alguma skill)
                    open = 0;
                    for (int i = 1; i < 6; i++)
                        if (skills.Any(s => Group(s) == i)) { open = i; break; }
                    if (!skills.Any(s => Group(s) == open)) open = 0;
                    chosen = true;
                }
                // posições das abas: as abaixo da aberta descem o tamanho do conteúdo (6 caixas)
                for (int i = 0; i < tabs.Count; i++)
                {
                    tabs[i].Position = new Vector2(tabs[i].Position.X, i * 20 + (i > open ? 266 : 0));
                    tabs[i].ToggleMode = true;
                    tabs[i].SetPressedNoSignal(i == open);
                    // conteúdo (2º grupo filho) só na aba aberta
                    foreach (var g in tabs[i].GetChildren().OfType<Control>().Where(c => c.Name.ToString().StartsWith("INTER_")))
                        if (g.GetChildren().Count > 0 && !g.GetChildren().OfType<Control>().Any(x => x.Name.ToString().StartsWith("INTER_NEW_GROUP") && x.GetChildren().OfType<Label>().Any()))
                            g.Visible = i == open || isMaster && i == 0 && open == 0;
                }
                var all = skills.Where(s => Group(s) == open).OrderBy(s => s.Is2008 ? 1 : 0).ThenBy(s => s.Id).ToList();
                int npages = Math.Max(1, (all.Count + 5) / 6);
                var tier = all.Skip(page % npages * 6).Take(6).ToList();
                // as caixas ficam na aba 0 (mestre) ou na aba aberta (informações)
                int boxTab = isMaster ? 0 : open;
                if (isMaster)
                {
                    // move o conteúdo do mestre para baixo da aba aberta
                    var content = v.N("INTER_SKILLMASTER_SLOT_GROUP");
                    if (content != null && tabs.Count > open)
                    {
                        if (content.GetParent() != tabs[open]) { content.GetParent().RemoveChild(content); tabs[open].AddChild(content); }
                        content.Visible = true;
                    }
                }
                int n = 0;
                foreach (var (slot, name, level, up, down) in Boxes(boxTab))
                {
                    var s = n < tier.Count ? tier[n] : null;
                    n++;
                    var box = name?.GetParent<Control>();
                    if (box != null) box.Visible = s != null;
                    if (s == null || slot == null) continue;
                    hud.C.Skills.TryGetValue(s.Id, out int lv);
                    var us = slot.GetChildren().OfType<UiSlot>().FirstOrDefault();
                    if (us == null)
                    {
                        us = new UiSlot { Size = new Vector2(32, 32), Name = "Icon" };
                        slot.AddChild(us);
                    }
                    us.Icon = UiKit.SkillIcon(s);
                    us.Dim = lv <= 0;
                    us.TooltipText = UiKit.SkillTooltip(s, lv) + (lv > 0 && !s.IsPassive ? UiKit.Hint("Arraste para a barra de atalhos.") : "");
                    var sid = s.Id;
                    us.DragPayload = () => hud.C.Skills.TryGetValue(sid, out int l2) && l2 > 0 && !hud.Db.Skills[sid].IsPassive ? "skill:" + sid : null;
                    us.QueueRedraw();
                    if (name != null) name.Text = s.Name;
                    if (level != null)
                    {
                        string extra = "";
                        if (isMaster)
                        {
                            string why = hud.C.CanLearn(hud.Db, s);
                            int price = lv < s.MaxLevel ? s.At(lv + 1).Price : 0;
                            extra = lv >= s.MaxLevel ? " · máx." : $" · {price}$";
                            if (up != null)
                            {
                                up.Visible = lv < s.MaxLevel;
                                up.Disabled = why != "";
                                up.TooltipText = why == "" ? $"Aprender nível {lv + 1} por {price} de ouro" : why;
                                foreach (var con in up.GetSignalConnectionList(BaseButton.SignalName.Pressed)) up.Disconnect(BaseButton.SignalName.Pressed, (Callable)con["callable"]);
                                up.Pressed += () => { hud.Sim.CmdLearn(sid); hud.RefreshMaster(); };
                            }
                            if (down != null) down.Visible = false;
                        }
                        level.Text = isMaster ? $"Nv {lv}/{s.MaxLevel}{extra}" : $"Nível {lv}/{s.MaxLevel}";
                        level.ClipText = true;
                        level.AutowrapMode = TextServer.AutowrapMode.Off;
                        if (isMaster) level.Size = new Vector2(92, level.Size.Y);
                    }
                }
            }
        }

        // ================================================================ inventário (I)
        static readonly (string node, string slot)[] EquipSlots =
        {
            ("EQUIP_HELMET", "head"), ("EQUIP_RIGHTHAND_01", "weapon"), ("EQUIP_LEFTHAND_01", "shield"), ("EQUIP_BODY", "body"),
            ("EQUIP_BELT", "belt"), ("EQUIP_GLOVE", "arms"), ("EQUIP_FOOT", "feet"), ("EQUIP_RIGHT_RING", "ring"),
            ("EQUIP_LEFT_RING", "ring2"), ("EQUIP_AMULET", "amulet"), ("EQUIP_SHELTOM", "sheltom"),
        };
        readonly Dictionary<string, UiSlot> equipSlots = new Dictionary<string, UiSlot>();
        readonly List<UiSlot> bag = new List<UiSlot>();
        public IReadOnlyList<UiSlot> BagSlots => bag;
        int invTab;

        /// <summary>
        /// O que cada espaço da mochila mostra: itens acumuláveis (poções, materiais...) iguais ficam num espaço só,
        /// com a quantidade (até o limite de pilha do item). index = posição do primeiro deles na lista do personagem.
        /// </summary>
        List<(int index, int count)> BagView()
        {
            var outp = new List<(int, int)>();
            var open = new Dictionary<string, int>();   // id -> posição em outp da pilha ainda não cheia
            for (int i = 0; i < C.Inventory.Count; i++)
            {
                var id = C.Inventory[i];
                int stack = Db.Item(id)?.Stack ?? 1;
                if (stack > 1 && open.TryGetValue(id, out int at) && outp[at].Item2 < stack)
                {
                    outp[at] = (outp[at].Item1, outp[at].Item2 + 1);
                    continue;
                }
                outp.Add((i, 1));
                if (stack > 1) open[id] = outp.Count - 1;
            }
            return outp;
        }

        int BagIndex(int slot) { var v = BagView(); return slot < v.Count ? v[slot].index : -1; }
        SubViewport previewVp;
        Node3D previewRoot;
        CharacterView preview;

        void BuildInventory()
        {
            ui.SetText("INTER_INVEN_TEXT", OrigUiDb.Text(472));
            foreach (var n in new[] { "EQUIP_LEFTHAND_02", "EQUIP_RIGHTHAND_02", "INTER_INVEN_SLOT_SELECT" })
                ui.Show(n, false);
            foreach (var (node, slot) in EquipSlots)
            {
                var s = ui.N<UiSlot>(node);
                if (s == null) continue;
                string sl = slot;
                equipSlots[slot] = s;
                s.RightClick += _ => Sim.CmdUnequip(sl);
                s.DragPayload = () => C.Equip.ContainsKey(sl) ? "equip:" + sl : null;
                string want = sl == "ring2" ? "ring" : sl;
                // PROJETO: a 2ª garra do Blade Runner vai no espaço do escudo (mão esquerda)
                s.Accepts = d => d.StartsWith("inv:") && InvItem(d) is ItemDef it && (it.Slot == want || sl == "shield" && C.CanOffhand(Db, it));
                s.Dropped = d => { if (want == "ring" || sl == "shield" || sl == "weapon") Sim.CmdEquipTo(int.Parse(d.Substring(4)), sl); else Sim.CmdUseItem(int.Parse(d.Substring(4))); };
            }
            for (int i = 0; i < 20; i++)
            {
                var s = ui.N<UiSlot>($"INTER_INVEN_SLOT_{i:000}");
                if (s == null) continue;
                int k = i;
                s.RightClick += _ => { int bi = BagIndex(invTab * 20 + k); if (bi >= 0) BagAction(bi); };
                s.DragPayload = () => { int bi = BagIndex(invTab * 20 + k); return bi >= 0 ? "inv:" + bi : null; };
                s.Accepts = d => d.StartsWith("equip:") || d.StartsWith("wh:") || d.StartsWith("shop:");
                s.Dropped = d =>
                {
                    if (d.StartsWith("equip:")) Sim.CmdUnequip(d.Substring(6));
                    else if (d.StartsWith("wh:")) Sim.CmdTakeOut(int.Parse(d.Substring(3)));
                    else if (d.StartsWith("shop:")) Sim.CmdBuy(d.Substring(5));
                };
                bag.Add(s);
            }
            for (int t = 0; t < 3; t++)
            {
                int k = t;
                ui.OnPress($"INTER_INVEN_TAB_0{t + 1}", () => { invTab = k; RefreshInventory(); });
            }
            // troca de armas (as abas "1" e "2" do original em cima da arma e do escudo; tecla Y)
            foreach (var side in new[] { "RIGHT", "LEFT" })
                for (int n = 1; n <= 2; n++)
                {
                    int set = n;
                    ui.OnPress($"INTER_INVEN_{side}_TAB_0{n}", () => { if (C.ActiveSet != set) Sim.CmdSwapWeapons(); else RefreshInventory(); });
                }
            // prévia 3D do personagem no lugar da imagem "INVEN_CHAR_VIEW"
            var view = ui.N("INVEN_CHAR_VIEW");
            if (view is TextureRect tr)
            {
                tr.Texture = null;
                var svc = new SubViewportContainer { Stretch = true, Size = view.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
                view.AddChild(svc);
                previewVp = new SubViewport { OwnWorld3D = true, TransparentBg = true, Size = new Vector2I((int)view.Size.X * 2, (int)view.Size.Y * 2) };
                svc.AddChild(previewVp);
                previewRoot = new Node3D();
                previewVp.AddChild(previewRoot);
                var cam = new Camera3D { Fov = 30 };
                previewVp.AddChild(cam);
                cam.Position = new Vector3(0, 0.95f, 4.3f);
                cam.LookAt(new Vector3(0, 0.85f, 0));
                previewVp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 25, 0), LightEnergy = 1.2f });
                previewVp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.55f, 0.55f, 0.6f) } });
            }
        }

        void BagAction(int i)
        {
            if (i >= C.Inventory.Count) return;
            if (CraftBagAction(i)) return;
            if (AgingBagAction(i)) return;
            if (ShopOpen) { Sim.CmdSell(i); return; }
            if (WarehouseOpen) { Sim.CmdStore(i); return; }
            var it = Db.Item(C.Inventory[i]);
            if (it != null && it.IsPotion && Input.IsKeyPressed(Key.Shift))
            {
                int k = Array.FindIndex(C.Hotbar, h => string.IsNullOrEmpty(h));
                if (k >= 0) { C.Hotbar[k] = "item:" + it.Id; RefreshHotbar(); }
                return;
            }
            Sim.CmdUseItem(i);
        }

        public void RefreshInventory()
        {
            RefreshHotbar();
            RefreshFace();
            if (InvWin.Visible) RefreshInvWindow();
            if (ShopWin.Visible) RefreshShop();
            if (CraftOpen) RefreshCraft();
            if (AgingOpen) RefreshAging();
            RefreshWear();
            if (WarehouseWin.Visible) RefreshWarehouse();
            if (MasterWin.Visible) RefreshMaster();
            if (CharWin.Visible) RefreshInfo();
        }

        void RefreshInvWindow()
        {
            foreach (var (_, slot) in EquipSlots)
            {
                if (!equipSlots.TryGetValue(slot, out var s)) continue;
                C.Equip.TryGetValue(slot, out var id);
                var it = Db.Item(id);
                s.Icon = UiKit.ItemIcon(it);
                s.Badge = RefineBadge(id);
                s.TooltipText = it != null ? UiKit.ItemTooltip(it, id) + UiKit.Hint("(botão direito: tirar)") : "";
                s.Dim = ItemRef.Broken(Db, id);
                s.QueueRedraw();
            }
            for (int t = 0; t < 3; t++)
                if (ui.N<UiButton>($"INTER_INVEN_TAB_0{t + 1}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(t == invTab); b.QueueRedraw(); }
            foreach (var side in new[] { "RIGHT", "LEFT" })
                for (int n = 1; n <= 2; n++)
                    if (ui.N<UiButton>($"INTER_INVEN_{side}_TAB_0{n}") is UiButton sb)
                    {
                        sb.ToggleMode = true; sb.SetPressedNoSignal(C.ActiveSet == n);
                        var src = C.ActiveSet == n ? C.Equip : C.OtherSet;
                        src.TryGetValue("weapon", out var sw); src.TryGetValue("shield", out var ss);
                        sb.TooltipText = $"Conjunto de armas {n}{(C.ActiveSet == n ? " (em uso)" : "")}\nArma: {Db.Item(sw)?.Name ?? "—"}\nEscudo: {Db.Item(ss)?.Name ?? "—"}\n\nY ou clique: trocar de conjunto";
                        sb.QueueRedraw();
                    }
            var view = BagView();
            for (int k = 0; k < bag.Count; k++)
            {
                int vi = invTab * 20 + k;
                var s = bag[k];
                string bid = vi < view.Count ? C.Inventory[view[vi].index] : null;
                var it = Db.Item(bid);
                s.Badge = vi < view.Count && view[vi].count > 1 ? view[vi].count.ToString() : RefineBadge(bid);
                s.Icon = UiKit.ItemIcon(it);
                s.Dim = it != null && it.IsEquip && Formulas.CanEquip(it, C.Level, C.Attrs, C.Class(Db)?.BaseClass ?? 0) != "";
                string extra = "";
                if (it != null)
                {
                    if (CraftOpen && it.IsEquip) extra = UiKit.Hint("(botão direito: decompor)");
                    else if (AgingOpen && (it.IsEquip || it.Id.StartsWith("51510"))) extra = UiKit.Hint("(botão direito: pôr no refino)");
                    else if (ShopOpen) extra = UiKit.Hint($"(botão direito: vender por {C.SellPrice(Db, bid)})");
                    else if (WarehouseOpen) extra = UiKit.Hint(Warehouse.CanStore(it) ? "(botão direito: guardar no armazém)" : "(não pode ir para o armazém)");
                    else if (it.IsPotion) extra = UiKit.Hint("(botão direito: usar   Shift+botão direito: pôr na barra)");
                    else if (it.Effects.Any(e => e.Length > 2 && e[0] == 11100)) extra = UiKit.Hint("(botão direito: usar)");
                    else if (Db.BookSkill.ContainsKey(it.Id))
                    {
                        string why = C.CanRead(Db, it.Id);
                        extra = why == "" ? "" : UiKit.Hint($"({why})");
                        s.Dim = why != "";
                    }
                    else
                    {
                        string why = Formulas.CanEquip(it, C.Level, C.Attrs, C.Class(Db)?.BaseClass ?? 0);
                        extra = UiKit.Hint(why == "" ? "(botão direito ou arrastar: equipar)" : $"({why})");
                        if (C.Equip.TryGetValue(it.Slot, out var cur) && Db.Item(cur) is ItemDef ci) extra += UiKit.ItemTooltip(ci, cur, "Equipado agora");
                    }
                }
                s.TooltipText = it != null ? UiKit.ItemTooltip(it, bid) + extra : "";
                s.QueueRedraw();
            }
            ui.SetText("INTER_INVEN_MONEY_TEXT", Money(C.Gold));
            int weight = C.Inventory.Sum(x => Db.Item(x)?.Weight ?? 0) + C.Equip.Values.Sum(x => Db.Item(x)?.Weight ?? 0);
            ui.SetText("INTER_INVEN_WEIGHT_TEXT", $"Peso {weight}/{(Sim?.Player?.Sheet?.CarryLimit ?? 0):0}   ·   {C.SlotsUsed(Db)}/{Character.InventorySize}");
            if (previewRoot != null)
            {
                if (preview == null) { preview = new CharacterView(); previewRoot.AddChild(preview); }
                preview.Build(Db, C);
                preview.Sync(Sim.StanceOf(Sim.Player).Idle, 1, true, -2 - C.Equip.Count);
            }
        }

        // ================================================================ loja
        readonly List<UiSlot> shopSlots = new List<UiSlot>();
        int shopTab;
        void BuildStore()
        {
            ui.SetText("INTER_STORE_TEXT", OrigUiDb.Text(445));
            ui.Show("INTER_STORE_SLOT_SELECT", false);
            for (int i = 0; i < 45; i++)
            {
                var s = ui.N<UiSlot>($"INTER_STORE_SLOT_{i:000}");
                if (s == null) continue;
                int k = i;
                s.RightClick += _ => { var id = ShopItem(k); if (id != null) Sim.CmdBuy(id); };
                s.DragPayload = () => ShopItem(k) is string id ? "shop:" + id : null;
                s.Accepts = d => d.StartsWith("inv:");
                s.Dropped = d => Sim.CmdSell(int.Parse(d.Substring(4)));
                shopSlots.Add(s);
            }
            for (int t = 0; t < 3; t++)
            {
                int k = t;
                ui.OnPress($"INTER_STORE_TAB_0{t + 1}", () => { shopTab = k; RefreshShop(); });
            }
            foreach (var l in ui.All("INTER_NEW_TEXT").OfType<Label>().Where(l => l.GetParent()?.Name.ToString().StartsWith("INTER_STORE_ALL_REPAIR_BUTTON") == true)) l.Text = "Tudo";
            ui.OnPress("INTER_STORE_REPAIR_BUTTON", () => Log("Seus itens não precisam de conserto (desgaste ainda não existe)."));
            ui.OnPress("INTER_STORE_ALL_REPAIR_BUTTON", () => Log("Seus itens não precisam de conserto (desgaste ainda não existe)."));
        }

        List<string> ShopList() => OpenNpc?.Def.Role == "zones" ? Simulation.HighLevelShop(Db, C.Level)
            : OpenNpc?.Def.Shop.Where(i => Db.Item(i) != null).ToList() ?? new List<string>();

        string ShopItem(int k)
        {
            var l = ShopList();
            int i = shopTab * 45 + k;
            return i < l.Count ? l[i] : null;
        }

        void RefreshShop()
        {
            var role = OpenNpc?.Def.Role ?? "";
            ui.Show("INTER_STORE_ICON_WEAPON", role == "weapon" || role == "armor" || role == "zones");
            ui.Show("INTER_STORE_ICON_POTION", role != "weapon" && role != "armor" && role != "accessory" && role != "zones");
            ui.Show("INTER_STORE_ICON_ACCESSORY", role == "accessory");
            for (int t = 0; t < 3; t++)
                if (ui.N<UiButton>($"INTER_STORE_TAB_0{t + 1}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(t == shopTab); b.Visible = t * 45 < Math.Max(1, ShopList().Count); b.QueueRedraw(); }
            for (int k = 0; k < shopSlots.Count; k++)
            {
                var s = shopSlots[k];
                var it = Db.Item(ShopItem(k));
                s.Icon = UiKit.ItemIcon(it);
                s.Dim = it != null && it.Price > C.Gold;
                string why = it != null && it.IsEquip ? Formulas.CanEquip(it, C.Level, C.Attrs, C.Class(Db)?.BaseClass ?? 0) : "";
                s.TooltipText = it == null ? "" : UiKit.ItemTooltip(it) + UiKit.Hint($"Preço na loja: {it.Price} ouro" + (why != "" ? $"\n({why})" : "") + "\n(botão direito ou arrastar: comprar)");
                s.QueueRedraw();
            }
            ui.SetText("INTER_STORE_MONEY_TEXT", Money(C.Gold));
        }

        // ================================================================ armazém
        readonly List<UiSlot> whSlots = new List<UiSlot>();
        int whTab;
        void BuildWarehouse()
        {
            ui.SetText("INTER_WAREHOUSE_TEXT", OrigUiDb.Text(486));
            ui.Show("INTER_WAREHOUSE_SLOT_SELECT", false);
            for (int i = 0; i < Warehouse.PerTab; i++)
            {
                var s = ui.N<UiSlot>($"INTER_WAREHOUSE_SLOT_{i:000}");
                if (s == null) continue;
                int k = i;
                s.RightClick += _ => Sim.CmdTakeOut(whTab * Warehouse.PerTab + k);
                s.DragPayload = () => whTab * Warehouse.PerTab + k < Sim.Storage.Items.Count ? "wh:" + (whTab * Warehouse.PerTab + k) : null;
                s.Accepts = d => d.StartsWith("inv:");
                s.Dropped = d => Sim.CmdStore(int.Parse(d.Substring(4)));
                whSlots.Add(s);
            }
            for (int t = 0; t < 3; t++)
            {
                int k = t;
                ui.OnPress($"INTER_WAREHOUSE_TAB_0{t + 1}", () => { whTab = k; RefreshWarehouse(); });
            }
            ui.OnPress("INTER_WAREHOUSE_MONEY_IN_BUTTON", () => Msg.Number($"Depositar quanto ouro?  (você tem {Money(C.Gold)})", v => Sim.CmdDepositGold(v)));
            ui.OnPress("INTER_WAREHOUSE_MONEY_OUT_BUTTON", () => Msg.Number($"Retirar quanto ouro?  (no armazém: {Money(Sim.Storage.Gold)})", v => Sim.CmdWithdrawGold(v)));
        }

        public void OpenWarehouse()
        {
            CloseNpcMode();
            whTab = 0;
            WarehouseWin.Visible = true;
            InvWin.Visible = true;
            WarehouseWin.MoveToFront();
            RefreshInventory();
        }

        void RefreshWarehouse()
        {
            var w = Sim.Storage;
            for (int t = 0; t < 3; t++)
                if (ui.N<UiButton>($"INTER_WAREHOUSE_TAB_0{t + 1}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(t == whTab); b.QueueRedraw(); }
            for (int k = 0; k < whSlots.Count; k++)
            {
                int i = whTab * Warehouse.PerTab + k;
                var it = i < w.Items.Count ? Db.Item(w.Items[i]) : null;
                var s = whSlots[k];
                s.Icon = UiKit.ItemIcon(it);
                s.TooltipText = it != null ? UiKit.ItemTooltip(it, w.Items[i]) + UiKit.Hint("(botão direito ou arrastar: retirar)") : "";
                s.QueueRedraw();
            }
            ui.SetText("INTER_WARE_MONEY_TEXT", Money(w.Gold));
        }

        // ================================================================ mestre de skills
        void BuildMaster()
        {
            ui.SetText("INTER_SKILLMASTER_TEXT", OrigUiDb.Text(453));
            ui.SetText("INTER_SKILMASTERL_POINT_TEXT", "Ouro");
            masterSkills = new SkillAccordion(this, ui, "INTER_SKILLMASTER_TAB_", null, null, null, null, true);
        }

        public void RefreshMaster()
        {
            if (OpenNpc == null) return;
            int cls = OpenNpc.Def.SkillClass;
            bool mine = cls == C.Class(Db)?.BaseClass;
            ui.SetText("INTER_SKILLMASTER_TEXT", mine ? OrigUiDb.Text(453) : $"Mestre de {ClassName(cls)}");
            var list = mine ? C.AvailableSkills(Db).ToList() : Db.Skills.Values.Where(s => s.ClassId == cls && s.Is2008 == GameDb.Classes2008.Contains(cls) && s.Tier <= 2).OrderBy(s => s.Id).ToList();
            masterSkills.Refresh(list, true);
            ui.SetText("INTER_SKILLMASTER_POINT_INPUT_TEXT", Money(C.Gold));
            if (!mine) foreach (var b in Enumerable.Range(0, 6).Select(i => ui.N<BaseButton>($"INTER_SKILLMASTER_UP_BUTTON_{i:000}"))) if (b != null) b.Visible = false;
        }

        // ================================================================ mapa da região (M)
        BigMapDraw bigMap;
        void BuildMap()
        {
            var img = ui.N("INTER_MAP_IMAGE");
            if (img is TextureRect tr)
            {
                tr.Texture = null;
                bigMap = new BigMapDraw { W = W, Tex = MapTex.MapImage(Sim.Map), Size = img.Size, Name = "BigMap" };
                img.AddChild(bigMap);
            }
            ui.Show("INTER_LARGEMAP_PLAYER", false);
            ui.Show("INTER_SHOW_WORLD_MAP_BUTTON", false);
            ui.Show("INTER_MAP_WINDOW_SCALE_BUTTON", false);
            ui.SetText("INTER_MAP_TEXT", Sim.Map.Name);
        }

        void RefreshMap() => ui.SetText("INTER_MAP_TEXT", Sim.Map.Name);

        public void ToggleMap()
        {
            MapWin.Visible = !MapWin.Visible;
            if (MapWin.Visible) { MapWin.MoveToFront(); RefreshMap(); }
        }

        // ================================================================ mapa de portos (navio)
        void BuildPortal()
        {
            foreach (var c in ui.N("INTER_PORTAL_DIR_GROUP")?.GetChildren().OfType<Control>() ?? Enumerable.Empty<Control>()) c.Visible = false;
            ui.Show("INTER_SHOW_PORTAL_MAP_BUTTON", false);
            ui.Show("INTER_PORTAL_WINDOW_SCALE_BUTTON", false);
            ui.SetText("INTER_PORTAL_TEXT", "Viagem de navio");
            foreach (var kv in ui.Named.Where(k => k.Key.StartsWith("INTER_MAPBUTTON_")))
            {
                if (!int.TryParse(kv.Key.Substring("INTER_MAPBUTTON_".Length), out int port)) continue;
                foreach (var b in kv.Value.OfType<BaseButton>())
                {
                    int pp = port;
                    b.Pressed += () => GoPort(pp);
                    b.MouseEntered += () => ui.SetText("INTER_PORTALDEST_TEXT", PortName(pp));
                    var l = new Label { Text = PortName(port), Position = new Vector2(-30, 30), Size = new Vector2(92, 16), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
                    l.AddThemeFontOverride("font", OrigView.UiFont);
                    l.AddThemeFontSizeOverride("font_size", 11);
                    l.AddThemeColorOverride("font_color", UiKit.Gold);
                    l.AddThemeColorOverride("font_outline_color", Colors.Black);
                    l.AddThemeConstantOverride("outline_size", 4);
                    b.AddChild(l);
                }
            }
        }

        string PortName(int port) => Db.Ports.TryGetValue(port, out var p) && Db.Maps.TryGetValue(p.Map, out var m) ? m.Name : port.ToString();

        void GoPort(int port)
        {
            var here = Sim.Map.Port;
            if (here == null) return;
            if (port == here.Id) { Log("Você já está aqui."); return; }
            if (!here.Destinations.Contains(port)) { Log("Não há navio para esse porto daqui."); return; }
            Msg.Confirm($"Viajar para {PortName(port)}?", () => { CloseNpcWindows(); W.Travel(port); });
        }

        void OpenPortal()
        {
            CloseNpcMode();
            TravelWin.Visible = true;
            TravelWin.MoveToFront();
            var here = Sim.Map.Port;
            ui.SetText("INTER_PORTALSTART_TEXT", here != null ? PortName(here.Id) : "");
            ui.SetText("INTER_PORTALDEST_TEXT", "");
            ui.SetText("INTER_PORTALCOST_TEXT", "Grátis");
            foreach (var kv in ui.Named.Where(k => k.Key.StartsWith("INTER_MAPBUTTON_")))
                if (int.TryParse(kv.Key.Substring("INTER_MAPBUTTON_".Length), out int port))
                    foreach (var b in kv.Value.OfType<BaseButton>())
                        b.Modulate = here != null && (here.Destinations.Contains(port) || here.Id == port) ? Colors.White : new Color(1, 1, 1, 0.35f);
        }

        // ================================================================ modo NPC (conversa)
        HBoxContainer npcButtons;
        void BuildNpcMode()
        {
            ui.OnPress("INTER_NPCMODE_NEXT", CloseNpcWindows);
            foreach (var l in ui.All("INTER_NEW_TEXT").OfType<Label>().Where(l => l.GetParent()?.Name.ToString().StartsWith("INTER_NPCMODE_NEXT") == true)) l.Text = "Tchau";
            var sg = ui.N("INTER_NPCMODE_SPEECH_GROUP");
            npcButtons = new HBoxContainer { Position = new Vector2(8, 120), MouseFilter = Control.MouseFilterEnum.Ignore };
            npcButtons.AddThemeConstantOverride("separation", 10);
            (sg ?? NpcWin).AddChild(npcButtons);
            foreach (var n in new[] { "INTER_NPC_SPEECH_MAIN_TEXT01", "INTER_NPC_SPEECH_MAIN_TEXT02" })
                foreach (var l in ui.All(n).OfType<Label>()) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.Size = new Vector2(l.Size.X, 60); }
        }

        Button NpcOption(string text, System.Action a) => UiKit.OrigButton(text, a, new Vector2(140, 26));

        public void ShowNpc(NpcEntity n)
        {
            CloseNpcWindows();
            OpenNpc = n;
            var d = n.Def;
            ui.SetText("INTER_NPC_SPEECH_NAME_TEXT", $"{d.Name}  —  {d.Title}");
            SetNpcText("");
            ui.SetText("INTER_NPC_SPEECH_MAIN_TEXT01", W.Greeting(d));
            ui.SetText("INTER_NPC_SPEECH_MAIN_TEXT02", "");
            foreach (var c in npcButtons.GetChildren()) c.QueueFree();
            if (d.Shop.Count > 0) npcButtons.AddChild(NpcOption("Loja", () => { CloseNpcMode(); shopTab = 0; ShopWin.Visible = true; InvWin.Visible = true; ShopWin.MoveToFront(); RefreshInventory(); }));
            if (d.Role == "skill")
                npcButtons.AddChild(NpcOption(d.SkillClass == C.Class(Db)?.BaseClass ? "Aprender skills" : "Ver skills", () => { CloseNpcMode(); MasterWin.Visible = true; MasterWin.MoveToFront(); RefreshMaster(); }));
            if (d.Role == "skill" && d.SkillClass == C.Class(Db)?.BaseClass && C.NextClass(Db) is ClassDef next)
            {
                // evolução de classe no mestre da própria classe
                string why = C.CanPromote(Db);
                if (why == "") why = Sim.PromoteQuestNeeded();
                var pb = NpcOption($"Evoluir para {next.Name}", () =>
                {
                    if (Sim.CmdPromote() == "") { RefreshInfo(); ShowNpc(n); }
                });
                pb.CustomMinimumSize = new Vector2(190, 26);
                pb.Disabled = why != "";
                pb.TooltipText = why == "" ? $"{ClassName(C.ClassId)} → {next.Name}: +{Character.PromotePoints} pontos e camada {Character.MaxSkillTier(next.Tier)} de skills"
                                           : $"{next.Name}: {why}";
                if (why != "") pb.Text = $"Evoluir para {next.Name} (nível {ClassDef.PromoteLevel(next.Tier)})";
                npcButtons.AddChild(pb);
                ui.SetText("INTER_NPC_SPEECH_MAIN_TEXT02", why == ""
                    ? $"Você está pronto para se tornar {next.Name}."
                    : C.CanPromote(Db) == "" ? $"Para virar {next.Name}, primeiro {why}."
                    : $"Volte no nível {ClassDef.PromoteLevel(next.Tier)} e eu farei de você um {next.Name}.");
            }
            if (d.Role == "travel") npcButtons.AddChild(NpcOption("Viajar de navio", OpenPortal));
            if (d.Role == "warehouse") npcButtons.AddChild(NpcOption("Armazém", OpenWarehouse));
            if (d.Role == "craft") npcButtons.AddChild(NpcOption("Criar itens", OpenCraft));
            if (d.Role == "intensify") npcButtons.AddChild(NpcOption("Refinar", OpenAging));
            if (d.Role == "zones") npcButtons.AddChild(NpcOption("Loja", () => { CloseNpcMode(); shopTab = 0; ShopWin.Visible = true; InvWin.Visible = true; ShopWin.MoveToFront(); RefreshInventory(); }));
            if (d.Role == "zones") npcButtons.AddChild(NpcOption(Sim.Map.HighZone ? "Zonas / voltar" : "Zonas de nível alto", OpenZones));
            AddRepairOption(d);
            NpcWin.Visible = true;
            NpcWin.MoveToFront();
            SetCinema(true);
            ShowNpcQuests(n);
            // câmera de frente para o NPC: do topo da cabeça até a cintura (3/4 de cima do corpo) cabem entre 8% e 66%
            // da altura da tela (embaixo fica o diálogo). Com o FOV vertical da câmera, a distância sai da conta.
            float h = W.VisualHeight(n.Id);
            var front = new Vector3(Mathf.Sin(n.Facing), 0, Mathf.Cos(n.Facing));
            var side = new Vector3(front.Z, 0, -front.X);
            float tanHalf = Mathf.Tan(Mathf.DegToRad(W.Rig.Cam.Fov * 0.5f));
            float span = 0.75f * h;                                   // do topo da cabeça até a cintura
            float dist = span / ((0.84f + 0.32f) * tanHalf);              // 8%..66% da tela
            dist = Mathf.Max(dist, 1.1f);
            float top = n.Y + h;
            float centerY = top - 0.84f * tanHalf * dist;
            var look = new Vector3(n.X, centerY, n.Z);
            W.Rig.CloseUp = (look + front * dist + side * 0.12f * dist, look);
            W.SetConversation(n.Id, true);
            ui.Show("INTER_AREA_TEXT", false);
        }

        /// <summary>Durante a conversa a interface some, como no original (só o diálogo embaixo).</summary>
        void SetCinema(bool on)
        {
            foreach (var w in new[] { quickWin, menuWin, chatWin, miniWin, targetWin, expWin, mainChar })
                if (w != null) w.Visible = !on && (w != targetWin || targetWin.Visible);
            if (!on && targetWin != null) targetWin.Visible = false;
        }

        void CloseNpcMode()
        {
            if (NpcWin.Visible) { NpcWin.Visible = false; SetCinema(false); }
            if (NpcQuestWin != null) NpcQuestWin.Visible = false;
            if (W?.Rig != null) W.Rig.CloseUp = null;
            W?.SetConversation(OpenNpc?.Id ?? -1, false);
        }

        public void CloseNpcWindows()
        {
            CloseNpcMode();
            OpenNpc = null;
            ShopWin.Visible = MasterWin.Visible = TravelWin.Visible = WarehouseWin.Visible = false;
            if (CraftWin != null) CraftWin.Visible = false;
            if (AgingWin != null) AgingWin.Visible = false;
            if (AgingResWin != null) AgingResWin.Visible = false;
            if (ZonesWin != null) ZonesWin.Visible = false;
            if (playerMenu != null) playerMenu.Visible = false;
            if (InvWin.Visible) RefreshInventory();
        }

        // ================================================================ ajuda (guia original)
        int helpGroup = 1, helpPage = 1;
        void BuildHelp()
        {
            ui.OnPress("INTER_HELP_CLOSE", () => HelpWin.Visible = false);
            ui.Show("INTER_HELP_HELP_BUTTON", false);
            string[] tabNames = { OrigUiDb.Text(616), OrigUiDb.Text(617) };
            for (int g = 1; g <= 2; g++)
            {
                int gg = g;
                if (ui.N<BaseButton>($"INTER_HELP_TAB_0{g}") is BaseButton b)
                {
                    b.Pressed += () => { helpGroup = gg; helpPage = 1; RefreshHelp(); };
                    AddCenteredLabel(b, tabNames[g - 1]);
                }
                for (int k = 1; k <= 10; k++)
                {
                    int kk = k;
                    ui.OnPress($"INTER_HELP_GROUP_0{g}_TAB_{k:00}", () => { helpGroup = gg; helpPage = kk; RefreshHelp(); });
                }
                ui.OnPress($"INTER_HELP_GROUP0{g}_UP", () => ScrollHelp(+40));
                ui.OnPress($"INTER_HELP_GROUP0{g}_DOWN", () => ScrollHelp(-40));
                ui.Show($"INTER_HELP_GROUP0{g}_BAR", false);
            }
            foreach (var page in ui.All("INTER_NEW_SCROLL_PAGE")) page.ClipContents = true;
            RefreshHelp();
        }

        static void AddCenteredLabel(Control b, string text)
        {
            var l = new Label { Text = text, Size = b.Size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", OrigView.UiFont);
            l.AddThemeFontSizeOverride("font_size", 12);
            l.AddThemeColorOverride("font_color", new Color(0.62f, 0.79f, 0.94f));
            b.AddChild(l);
        }

        void RefreshHelp()
        {
            for (int g = 1; g <= 2; g++)
            {
                ui.Show($"INTER_HELP_GROUP_0{g}", g == helpGroup);
                if (ui.N<UiButton>($"INTER_HELP_TAB_0{g}") is UiButton tb) { tb.ToggleMode = true; tb.SetPressedNoSignal(g == helpGroup); tb.QueueRedraw(); }
                for (int k = 1; k <= 10; k++)
                {
                    var page = ui.N($"INTER_HELP_GROUP0{g}_{k:000}");
                    if (page == null) continue;
                    page.Visible = g == helpGroup && k == helpPage;
                    page.Position = new Vector2(page.Position.X, 0);
                    if (ui.N<UiButton>($"INTER_HELP_GROUP_0{g}_TAB_{k:00}") is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(g == helpGroup && k == helpPage); b.QueueRedraw(); }
                }
            }
        }

        void ScrollHelp(float dy)
        {
            var page = ui.N($"INTER_HELP_GROUP0{helpGroup}_{helpPage:000}");
            if (page == null) return;
            float h = page.GetChildren().OfType<Control>().Select(c => c.Position.Y + c.Size.Y).DefaultIfEmpty(0).Max();
            float y = Mathf.Clamp(page.Position.Y + dy, Mathf.Min(0, 360 - h), 0);
            page.Position = new Vector2(page.Position.X, y);
        }

        // ================================================================ opções (O) — câmera e controles
        void BuildSettings()
        {
            SettingsWin = UiKit.Window(root, "Opções", new Vector2(300, 60), 460);
            var body = UiKit.Body((PanelContainer)SettingsWin);
            // abas: Geral (gráficos, câmera, som) e Atalhos (teclas da barra)
            var tabs = new TabContainer { CustomMinimumSize = new Vector2(440, 0) };
            tabs.AddThemeFontSizeOverride("font_size", 13);
            body.AddChild(tabs);
            var v = new VBoxContainer { Name = "Geral" };
            tabs.AddChild(v);
            var keysTab = new VBoxContainer { Name = "Atalhos" };
            tabs.AddChild(keysTab);
            BuildKeyTab(keysTab);
            var cam = W.Rig;
            var S = cam.S;
            void Slider(string label, double min, double max, double step, double val, System.Action<double> set, string fmt)
            {
                var row = new HBoxContainer();
                var l = UiKit.Text("", 14);
                l.CustomMinimumSize = new Vector2(190, 0);
                row.AddChild(l);
                var sl = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = val, CustomMinimumSize = new Vector2(220, 0), FocusMode = Control.FocusModeEnum.None };
                l.Text = $"{label}: {string.Format(fmt, val)}";
                sl.ValueChanged += x => { set(x); l.Text = $"{label}: {string.Format(fmt, x)}"; cam.ApplySettings(); };
                row.AddChild(sl);
                v.AddChild(row);
            }
            Slider("Distância", 3, 30, 0.5, S.Distance, x => { S.Distance = (float)x; cam.Dist = S.Distance; }, "{0:0.0} m");
            Slider("Inclinação", -80, -5, 1, S.Pitch, x => { S.Pitch = (float)x; cam.Pitch = Mathf.DegToRad(S.Pitch); }, "{0:0}°");
            Slider("Altura do foco", 0.5, 2.5, 0.05, S.Height, x => S.Height = (float)x, "{0:0.00} m");
            Slider("Campo de visão", 35, 90, 1, S.Fov, x => S.Fov = (float)x, "{0:0}°");
            Slider("Sensibilidade", 0.2, 3, 0.05, S.Sensitivity, x => S.Sensitivity = (float)x, "{0:0.00}");
            Slider("Suavidade", 3, 30, 1, S.Smooth, x => S.Smooth = (float)x, "{0:0}");
            if (Sfx.I != null)
            {
                var A = Sfx.I.S;
                void Vol(string label, float val, System.Action<float> set) =>
                    Slider(label, 0, 100, 1, val * 100, x => { set((float)x / 100f); Sfx.I.ApplyVolumes(); A.Save(); }, "{0:0}%");
                Vol("Volume geral", A.Master, x => A.Master = x);
                Vol("Música", A.Music, x => A.Music = x);
                Vol("Efeitos", A.Effects, x => A.Effects = x);
                Vol("Vozes", A.Voice, x => A.Voice = x);
            }
            // gráficos (PROJETO)
            var G = GraphicsSettings.I;
            var grow = new HBoxContainer();
            var gl = UiKit.Text("Resolução", 14); gl.CustomMinimumSize = new Vector2(190, 0); grow.AddChild(gl);
            var res = new OptionButton { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(220, 0) };
            foreach (var r in GraphicsSettings.Resolutions) res.AddItem($"{r.X} × {r.Y}{(r.X == 1920 ? " (Full HD)" : "")}");
            res.Selected = G.Res;
            res.ItemSelected += i => { G.Res = (int)i; G.Fullscreen = false; G.Save(); G.ApplyWindow(GetViewport()); };
            grow.AddChild(res);
            v.AddChild(grow);
            var srow = new HBoxContainer();
            var sl3 = UiKit.Text("Nitidez do 3D", 14); sl3.CustomMinimumSize = new Vector2(190, 0); srow.AddChild(sl3);
            var sc = new OptionButton { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(220, 0) };
            foreach (var x in new[] { "100% (normal)", "125%", "150% (HD de verdade)", "200% (placa forte)" }) sc.AddItem(x);
            sc.Selected = G.Scale;
            sc.ItemSelected += i => { G.Scale = (int)i; G.Save(); G.ApplyWindow(GetViewport()); };
            srow.AddChild(sc);
            v.AddChild(srow);
            var fs = new CheckBox { Text = "Tela cheia", ButtonPressed = G.Fullscreen, FocusMode = Control.FocusModeEnum.None };
            fs.Toggled += on => { G.Fullscreen = on; G.Save(); G.ApplyWindow(GetViewport()); };
            v.AddChild(fs);
            var enh = new CheckBox { Text = "Gráficos melhorados (antisserrilhado, brilho suave, cores)", ButtonPressed = G.Enhanced, FocusMode = Control.FocusModeEnum.None };
            enh.Toggled += on => { G.Enhanced = on; G.Save(); G.ApplyWindow(GetViewport()); };
            v.AddChild(enh);
            var follow = new CheckBox { Text = "Câmera segue atrás ao andar com W (tecla V)", ButtonPressed = S.FollowBehind, FocusMode = Control.FocusModeEnum.None };
            follow.Toggled += on => { S.FollowBehind = on; cam.ApplySettings(); };
            v.AddChild(follow);
            var inv = new CheckBox { Text = "Inverter eixo vertical do mouse", ButtonPressed = S.InvertY, FocusMode = Control.FocusModeEnum.None };
            inv.Toggled += on => { S.InvertY = on; cam.ApplySettings(); };
            v.AddChild(inv);
            v.AddChild(UiKit.Btn("Voltar câmera ao padrão (Home)", () => cam.ResetView()));
            var adv = new CheckBox { Text = "Mostrar as dicas do conselheiro", ButtonPressed = !(W?.Sim?.Player?.C?.AdviseOff ?? false), FocusMode = Control.FocusModeEnum.None };
            adv.Toggled += on => { if (W?.Sim?.Player?.C is Character ac) ac.AdviseOff = !on; if (!on && AdviserWin != null) AdviserWin.Visible = false; };
            v.AddChild(adv);
            v.AddChild(UiKit.Text("Mover: WASD/setas ou clique · Câmera: botão direito, roda, Q/E, PageUp/PageDown\nTab: alvo · F: atacar/falar/pegar · Espaço: pular · Y: trocar armas\n1..0 e F1..F9: atalhos · C/K: personagem/skills\nI: inventário · M: mapa · N: minimapa · T: +3 horas · Enter: chat · Esc: sistema", 12, new Color(0.8f, 0.85f, 0.9f)));
            SettingsWin.Visible = false;
        }

        // ---------------------------------------------------------------- jogar item no chão (PROJETO)
        string dragPayload;

        /// <summary>
        /// Arrastar um item do inventário e soltar fora das janelas joga o item no chão (peça rara, épica, lendária ou
        /// refinada pede confirmação). Tirar um atalho da barra arrastando para fora apaga o atalho.
        /// </summary>
        public override void _Notification(int what)
        {
            if (what == NotificationDragBegin)
            {
                var d = GetViewport().GuiGetDragData();
                dragPayload = d.VariantType == Variant.Type.String ? (string)d : null;
            }
            else if (what == NotificationDragEnd)
            {
                var pl = dragPayload;
                dragPayload = null;
                if (pl == null || W?.Sim?.Player == null || GetViewport().GuiIsDragSuccessful()) return;
                var over = GetViewport().GuiGetHoveredControl();
                if (over != null && over.IsVisibleInTree() && over.MouseFilter != Control.MouseFilterEnum.Ignore) return;   // soltou em cima de uma janela
                if (pl.StartsWith("inv:") && int.TryParse(pl.Substring(4), out int idx) && idx < C.Inventory.Count)
                {
                    string id = C.Inventory[idx];
                    var it = Db.Item(id);
                    if (it == null) return;
                    bool valuable = Rarity.Of(id).tier > 0 || Intensify.Parse(id).level > 0;
                    if (valuable) Msg.Confirm($"Jogar {it.Name} no chão?", () => { if (idx < C.Inventory.Count && C.Inventory[idx] == id) Sim.CmdDropItem(idx); RefreshInventory(); });
                    else Sim.CmdDropItem(idx);
                    RefreshInventory();
                }
                else if (pl.StartsWith("hot:") && int.TryParse(pl.Substring(4), out int hk) && hk < C.Hotbar.Length)
                {
                    C.Hotbar[hk] = "";
                    RefreshHotbar();
                }
            }
        }

        // ---------------------------------------------------------------- opções → Atalhos (PROJETO)
        int capturing = -1;
        readonly List<Button> keyButtons = new List<Button>();

        void BuildKeyTab(VBoxContainer v)
        {
            v.AddChild(UiKit.Text("Clique num espaço e aperte a nova tecla (pode usar Shift, Ctrl ou Alt).\nEsc cancela · Backspace deixa sem tecla.", 12, new Color(0.8f, 0.85f, 0.9f)));
            var grid = new GridContainer { Columns = 4 };
            grid.AddThemeConstantOverride("h_separation", 8);
            grid.AddThemeConstantOverride("v_separation", 3);
            v.AddChild(grid);
            keyButtons.Clear();
            for (int i = 0; i < KeyBinds.Slots; i++)
            {
                int k = i;
                var l = UiKit.Text($"{(i < 10 ? "Barra 1" : "Barra 2")} · {i % 10 + 1}", 12);
                l.CustomMinimumSize = new Vector2(92, 0);
                var b = UiKit.Btn(KeyBinds.Long(KeyBinds.Hotbar[i]), () => StartCapture(k), 12);
                b.CustomMinimumSize = new Vector2(110, 22);
                keyButtons.Add(b);
                grid.AddChild(l); grid.AddChild(b);
            }
            v.AddChild(UiKit.Btn("Voltar ao padrão (1..0 e F1..F9)", () => { KeyBinds.Reset(); RefreshKeyButtons(); RefreshHotbar(); }));
        }

        void StartCapture(int k)
        {
            capturing = k;
            RefreshKeyButtons();
            keyButtons[k].Text = "aperte uma tecla…";
        }

        void RefreshKeyButtons()
        {
            for (int i = 0; i < keyButtons.Count; i++) keyButtons[i].Text = KeyBinds.Long(KeyBinds.Hotbar[i]);
        }

        public override void _Input(InputEvent e)
        {
            if (capturing < 0 || e is not InputEventKey k || !k.Pressed || k.Echo) return;
            if (k.Keycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta) return;   // espera a tecla de verdade
            GetViewport().SetInputAsHandled();
            int slot = capturing;
            capturing = -1;
            if (k.Keycode == Key.Escape) { RefreshKeyButtons(); return; }
            long code = k.Keycode == Key.Backspace ? 0 : (long)k.GetKeycodeWithModifiers();
            // a mesma tecla em outro espaço sai de lá
            if (code != 0) for (int i = 0; i < KeyBinds.Slots; i++) if (KeyBinds.Hotbar[i] == code) KeyBinds.Hotbar[i] = 0;
            KeyBinds.Hotbar[slot] = code;
            KeyBinds.Save();
            RefreshKeyButtons();
            RefreshHotbar();
        }

        // ================================================================ loop
        public override void _Process(double delta)
        {
            SpinDisguise(delta);
            if (W?.Sim?.Player != null) TickPvp(askT);
            if (W?.Sim?.Player == null) return;
            float dt = (float)delta;
            t += dt;
            TickCollect(dt);
            TickBuffs(dt);
            TickAdviser(dt);
            TickOnline(dt);
            var p = Sim.Player;
            var s = p.Sheet;
            ui.SetText("INTER_MAIN_CHAR_NAME", C.Name);
            ui.SetText("INTER_MAIN_CHAR_LEVEL", C.Level.ToString());
            ui.SetText("INTER_MAIN_CHAR_HP_TEXT", $"{p.Hp:0}/{s.MaxHp:0}");
            ui.SetText("INTER_MAIN_CHAR_MP_TEXT", $"{p.Mp:0}/{s.MaxMp:0}");
            if (hpG != null) hpG.Value = p.Hp / Mathf.Max(1, s.MaxHp);
            if (mpG != null) mpG.Value = p.Mp / Mathf.Max(1, s.MaxMp);
            SetExp(C.Exp, Db.ExpNeeded(C.Level), C.Level >= Db.MaxLevel);
            ui.SetText("INTER_MINIMAP_TIME_TEXT", $"{ClockText(W.Hour)}   {(int)p.X}, {(int)-p.Z}");
            if (MapWin.Visible && bigMap != null) ui.SetText("INTER_MAP_WINDOW_POS_TEXT", bigMap.PositionText());
            if (CharWin.Visible && ((int)(t * 4)) % 2 == 0) RefreshInfo();
            UpdateCooldowns();
            if (preview != null && InvWin.Visible) previewRoot.Rotation = new Vector3(0, Mathf.Sin(t * 0.5f) * 0.7f, 0);
            if (areaT > 0)
            {
                areaT -= dt;
                if (ui.N<Label>("INTER_AREA_TEXT") is Label al) al.Modulate = new Color(1, 1, 1, Mathf.Clamp(areaT, 0, 1));
            }
        }

        /// <summary>Nome da região no meio da tela ao chegar (como no original).</summary>
        public void ShowArea(string name)
        {
            ui.SetText("INTER_AREA_TEXT", name);
            ui.Show("INTER_AREA_TEXT", true);
            if (ui.N<Label>("INTER_AREA_TEXT") is Label l)
            {
                l.AddThemeFontOverride("font", RichTip.TitleFont);
                l.AddThemeFontSizeOverride("font_size", 34);
                l.AddThemeColorOverride("font_color", UiKit.Gold);
                l.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.05f, 0));
                l.AddThemeConstantOverride("outline_size", 6);
            }
            areaT = 4;
        }
    }
}
