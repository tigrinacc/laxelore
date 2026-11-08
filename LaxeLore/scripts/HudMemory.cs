using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Sistemas de 2008 que o cliente deixou pela metade (core: SimulationMemory):
    /// · Memória de teleporte (tecla V): janela original INTER_WARP_MEMORY_WINDOW, 9 linhas. Clique na linha = ir
    ///   (gasta uma Viagem da Memória), marcador = guardar o lugar atual, X = apagar.
    /// · Janela de skills (K), aba Transformação: os monstros memorizados (INTER_DISGUISE_*), o selecionado girando
    ///   num quadro 3D; Transformar, Desfazer, Mascote (Pet Control) e Apagar.
    /// · Janela de skills, aba Combinação: receitas da Basic Combination.
    /// </summary>
    public partial class Hud
    {
        public Control WarpWin;
        OrigView warpView;
        Label warpInfo;

        void BuildWarpMemory()
        {
            warpView = OrigView.Build("INTER_WARP_MEMORY_WINDOW");
            root.AddChild(warpView);
            WarpWin = warpView.N("INTER_WARP_MEMORY_WINDOW");
            if (WarpWin == null) return;
            WarpWin.Visible = false;
            // a janela original não tem fundo nem título: um painel por trás, título e o fechar
            var bg = new Panel { Position = new Vector2(-6, -30), Size = new Vector2(WarpWin.Size.X + 12, WarpWin.Size.Y + 58), MouseFilter = Control.MouseFilterEnum.Stop, ShowBehindParent = true };
            bg.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(0.06f, 0.05f, 0.04f, 0.92f), UiKit.Border, 2, 4, 0));
            WarpWin.AddChild(bg);
            WarpWin.MoveChild(bg, 0);
            var title = UiKit.Text("Memória de teleporte", 13, UiKit.Gold);
            title.Position = new Vector2(4, -26);
            WarpWin.AddChild(title);
            var close = UiKit.Btn("X", () => WarpWin.Visible = false, 11);
            close.Position = new Vector2(WarpWin.Size.X - 24, -28); close.Size = new Vector2(22, 20);
            WarpWin.AddChild(close);
            warpInfo = UiKit.Text("", 11, new Color(0.8f, 0.8f, 0.8f));
            warpInfo.Position = new Vector2(4, WarpWin.Size.Y + 4);
            WarpWin.AddChild(warpInfo);
            for (int i = 0; i < Character.WarpMax; i++)
            {
                int slot = i;
                string n = $"INTER_WARP_MEMORY_SLOT{i + 1}";
                warpView.Show($"{n}_GROUP", true);
                warpView.OnPress($"{n}_BUTTON", () => { Act(Sim.CmdWarpGo(slot)); RefreshWarp(); });
                warpView.OnPress($"{n}_CHECK_BUTTON", () => { Act(Sim.CmdWarpSave(slot)); RefreshWarp(); });
                warpView.OnPress($"{n}_DELETE_BUTTON", () => { Sim.CmdWarpDelete(slot); RefreshWarp(); });
                foreach (var b in warpView.All($"{n}_CHECK_BUTTON")) b.TooltipText = "Guardar aqui o lugar onde você está";
                foreach (var b in warpView.All($"{n}_DELETE_BUTTON")) b.TooltipText = "Apagar este lugar";
                // o marcador e o X ficam por cima do botão da linha
                foreach (var g in warpView.All($"{n}_BUTTON_GROUP")) g.GetParent().MoveChild(g, -1);
            }
            Place(WarpWin, false);
        }

        void Act(string why) { if (!string.IsNullOrEmpty(why)) Log(why); }

        public void ToggleWarp()
        {
            if (WarpWin == null) return;
            WarpWin.Visible = !WarpWin.Visible;
            if (WarpWin.Visible) { WarpWin.MoveToFront(); RefreshWarp(); }
        }

        public void RefreshWarp()
        {
            if (WarpWin == null || !WarpWin.Visible) return;
            for (int i = 0; i < Character.WarpMax; i++)
            {
                string n = $"INTER_WARP_MEMORY_SLOT{i + 1}";
                var w = C.WarpMarks.FirstOrDefault(x => x.Slot == i);
                bool open = i < C.WarpSlots;
                warpView.SetText($"INTER_MEMORIZED_PLACE_SLOT{i + 1}_TEXT", !open ? "  (fechado: Pergaminho de Expansão)" : w != null ? "      " + w.Name : "      (vazio)");
                foreach (var l in warpView.All($"INTER_MEMORIZED_PLACE_SLOT{i + 1}_TEXT").OfType<Label>())
                    l.Modulate = !open ? new Color(0.5f, 0.5f, 0.5f) : w != null ? UiKit.Gold : new Color(0.75f, 0.75f, 0.75f);
                warpView.Show($"{n}_BUTTON_GROUP", open);
                warpView.Show($"{n}_DELETE_BUTTON", w != null);
                foreach (var b in warpView.All($"{n}_BUTTON").OfType<BaseButton>()) { b.Disabled = !open || w == null; b.TooltipText = w != null ? $"Ir para {w.Name}" : ""; }
            }
            int n2 = C.Inventory.Count(x => x == Simulation.ItemWarpGo);
            warpInfo.Text = $"Viagem da Memória na mochila: {n2}   ·   lugares abertos: {C.WarpSlots}/{Character.WarpMax}";
        }

        // ================================================================ aba Transformação da janela de skills
        int disguisePick = -1;
        SubViewport disguiseVp;
        Node3D disguiseStage;
        ActorView disguiseModel;
        string disguiseShown = "";
        int skillInfoTab;   // 0 skills, 1 transformação

        void BuildDisguiseTab()
        {
            if (TreeWin == null) return;
            var tab2 = treeView.N<UiButton>("INTER_SKILLINFO_INFO_TAB_02");
            var tab3 = treeView.N<UiButton>("INTER_SKILLINFO_INFO_TAB_03");
            var tab4 = treeView.N<UiButton>("INTER_SKILLINFO_INFO_TAB_04");
            if (tab2 == null || tab3 == null) return;
            treeView.Show("INTER_SKILLINFO_INFO_TAB_02", true);
            treeView.Show("INTER_SKILLINFO_INFO_TAB_03", true);
            treeView.SetText("INTER_SKILLINFO_INFO_TAB_03_TEXT", "Formas");
            tab2.Pressed += () => { skillInfoTab = 0; RefreshSkillInfoTab(); };
            tab3.Pressed += () => { skillInfoTab = 1; RefreshSkillInfoTab(); };
            if (tab4 != null)
            {
                treeView.Show("INTER_SKILLINFO_INFO_TAB_04", true);
                tab4.Position = tab3.Position + new Vector2(tab3.Position.X - tab2.Position.X, 0);
                treeView.SetText("INTER_SKILLINFO_INFO_TAB_04_TEXT", "Combinar");
                tab4.Pressed += () => { tab4.SetPressedNoSignal(false); ToggleCombination(); };
            }
            for (int i = 0; i < Character.MemorizedMax; i++)
            {
                int k = i;
                treeView.OnPress($"INTER_DISGUISE_MONSTER_BUTTON{i}", () => { disguisePick = k; RefreshDisguise(); });
                if (treeView.N($"INTER_DISGUISE_MONSTER_IMAGE{i}") is Control im)
                {
                    var l = UiKit.Text("", 10, UiKit.Gold);
                    l.Name = "Tag"; l.Size = new Vector2(32, 32); l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center;
                    l.AutowrapMode = TextServer.AutowrapMode.Arbitrary; l.ClipText = true; l.MouseFilter = Control.MouseFilterEnum.Ignore;
                    im.AddChild(l);
                }
            }
            treeView.SetText("INTER_DISGUISE_TEXT", "Transformar");
            treeView.SetText("INTER_DISGUISE_RELEASE_TEXT", "Desfazer");
            treeView.SetText("INTER_DISGUISE_SHARE_TEXT", "Mascote");
            treeView.SetText("INTER_DISGUISE_DEL_TEXT", "Apagar");
            treeView.OnPress("INTER_DISGUISE_BUTTON", () => { if (Picked() is string id) Act(Sim.CmdDisguise(id)); RefreshDisguise(); });
            treeView.OnPress("INTER_DISGUISE_RELEASE_BUTTON", () => { Sim.CmdUndisguise("Você desfez a transformação."); RefreshDisguise(); });
            treeView.OnPress("INTER_DISGUISE_SHARE_BUTTON", () =>
            {
                if (Sim.Pet != null && Sim.Pet.Def.Id == Picked()) Sim.CmdDismissPet();
                else if (Picked() is string id) Act(Sim.CmdCallPet(id));
                RefreshDisguise();
            });
            treeView.OnPress("INTER_DISGUISE_DEL_BUTTON", () => { if (Picked() is string id) { Sim.CmdForget(id); disguisePick = -1; } RefreshDisguise(); });
            // quadro 3D com o monstro escolhido girando
            if (treeView.N("INTER_DISGUISE_IMAGE") is Control frame)
            {
                var box = new SubViewportContainer { Stretch = true, Size = frame.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
                disguiseVp = new SubViewport { OwnWorld3D = true, TransparentBg = true, Size = (Vector2I)frame.Size };
                box.AddChild(disguiseVp);
                frame.AddChild(box);
                disguiseStage = new Node3D();
                disguiseVp.AddChild(disguiseStage);
                disguiseVp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.1f });
                disguiseVp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.7f, 0.7f, 0.7f) } });
                disguiseVp.AddChild(new Camera3D { Current = true, Position = new Vector3(0, 1.0f, 4.2f), RotationDegrees = new Vector3(-8, 0, 0), Fov = 40 });
            }
            RefreshSkillInfoTab();
        }

        /// <summary>Abre uma aba da janela de skills: 0 skills, 1 transformação, 2 combinação.</summary>
        public void SkillInfoTab(int t)
        {
            if (t == 2) { ToggleCombination(); return; }
            skillInfoTab = t; RefreshSkillInfoTab();
        }

        string Picked() => disguisePick >= 0 && disguisePick < C.Memorized.Count ? C.Memorized[disguisePick] : null;

        void RefreshSkillInfoTab()
        {
            if (TreeWin == null) return;
            bool dis = skillInfoTab == 1;
            treeView.Show("INTER_SKILLINFO_SKILLTREE_GROUP", !dis);
            treeView.Show("INTER_DISGUISE_GROUP", dis);
            treeView.Show("INTER_DISGUISE_BACK_GROUP", dis);
            foreach (var (n, k) in new[] { ("INTER_SKILLINFO_INFO_TAB_02", 0), ("INTER_SKILLINFO_INFO_TAB_03", 1) })
                foreach (var b in treeView.All(n).OfType<UiButton>()) { b.ToggleMode = true; b.SetPressedNoSignal(k == skillInfoTab); }
            if (dis) RefreshDisguise(); else RefreshSkillTree();
        }

        void SpinDisguise(double delta)
        {
            if (disguiseModel != null && IsInstanceValid(disguiseModel) && TreeWin != null && TreeWin.Visible)
                disguiseModel.RotateY((float)delta * 0.8f);
        }

        public void RefreshDisguise()
        {
            if (TreeWin == null || !TreeWin.Visible || skillInfoTab != 1) return;
            var mem = C.Memorized;
            if (disguisePick >= mem.Count) disguisePick = mem.Count - 1;
            if (disguisePick < 0 && mem.Count > 0) disguisePick = 0;
            for (int i = 0; i < Character.MemorizedMax; i++)
            {
                bool has = i < mem.Count;
                var d = has && Db.Monsters.TryGetValue(mem[i], out var md) ? md : null;
                if (treeView.N($"INTER_DISGUISE_MONSTER_IMAGE{i}")?.GetNodeOrNull<Label>("Tag") is Label tag)
                    tag.Text = d != null ? $"{d.Name.Substring(0, System.Math.Min(4, d.Name.Length))}\n{d.Level}" : "";
                foreach (var b in treeView.All($"INTER_DISGUISE_MONSTER_BUTTON{i}").OfType<UiButton>())
                {
                    b.Disabled = !has; b.ToggleMode = true; b.SetPressedNoSignal(i == disguisePick);
                    b.TooltipText = d != null ? $"{d.Name} (nível {d.Level})" : "Espaço livre: use um Orbe da Memória com um monstro como alvo.";
                }
            }
            var pick = Picked() is string pid && Db.Monsters.TryGetValue(pid, out var pd) ? pd : null;
            treeView.SetText("INTER_DISGUISE_NAME_TEXT", pick != null ? $"{pick.Name} (nível {pick.Level})" : "Nenhum monstro memorizado");
            treeView.SetText("INTER_DISGUISE_LEV_TEXT", "");
            int pet = C.Skills.TryGetValue(Simulation.SkillPetControl, out var pl) ? pl : 0;
            int scrolls = C.Inventory.Count(x => x == Simulation.ItemDisguise);
            string desc = pick == null
                ? "Use um Orbe da Memória com um monstro como alvo para memorizá-lo (nível até o seu; chefes pedem o Orbe da Memória Superior). Cabem 20."
                : $"Transformar gasta um Pergaminho de Transformação (você tem {scrolls}) e dura 10 minutos. Transformado, os monstros iguais a ele não atacam você, mas você não usa as próprias skills.\n" +
                  (pet > 0 ? $"Pet Control nível {pet}: mascotes até o nível {pet * 10}." : "Aprenda Pet Control para levar o monstro como mascote.");
            if (Sim.Disguise != null) desc = $"Transformado em {Sim.Disguise.Name} ({Sim.DisguiseT / 60:0} min restantes).\n" + desc;
            treeView.SetText("INTER_DISGUISE_DESC_TEXT", desc);
            foreach (var l in treeView.All("INTER_DISGUISE_DESC_TEXT").OfType<Label>()) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            treeView.SetText("INTER_DISGUISE_SKILL_TEXT", "");
            // nome e nível vêm com largura 0 no original: sem isso o texto quebra letra por letra
            foreach (var (n, wdt) in new[] { ("INTER_DISGUISE_NAME_TEXT", 180f), ("INTER_DISGUISE_LEV_TEXT", 90f) })
                foreach (var l in treeView.All(n).OfType<Label>()) { l.AutowrapMode = TextServer.AutowrapMode.Off; l.ClipText = false; l.CustomMinimumSize = new Vector2(wdt, 16); l.Size = new Vector2(wdt, 16); }
            treeView.SetText("INTER_DISGUISE_SHARE_TEXT", Sim.Pet != null && Sim.Pet.Def.Id == Picked() ? "Dispensar" : "Mascote");
            foreach (var b in treeView.All("INTER_DISGUISE_RELEASE_BUTTON").OfType<BaseButton>()) b.Disabled = Sim.Disguise == null;
            foreach (var n in new[] { "INTER_DISGUISE_BUTTON", "INTER_DISGUISE_DEL_BUTTON", "INTER_DISGUISE_SHARE_BUTTON" })
                foreach (var b in treeView.All(n).OfType<BaseButton>()) b.Disabled = pick == null;
            ShowDisguiseModel(pick);
        }

        void ShowDisguiseModel(MonsterDef d)
        {
            string key = d?.Id ?? "";
            if (disguiseStage == null || key == disguiseShown) return;
            disguiseShown = key;
            if (disguiseModel != null && IsInstanceValid(disguiseModel)) disguiseModel.QueueFree();
            disguiseModel = null;
            if (d == null) return;
            var av = new ActorView();
            disguiseStage.AddChild(av);
            av.Load($"res://assets/monsters/{d.Model}.glb", d.Scale, d.Ground);
            // cabe no quadro: escala pela altura
            float k = 1.9f / Mathf.Max(0.6f, av.Height);
            av.Scale = Vector3.One * Mathf.Min(1.6f, k);
            if (d.Roles.TryGetValue("idle", out var idle)) av.Sync(idle, 1, true, 1);
            disguiseModel = av;
        }

        // ================================================================ combinação (Basic Combination)
        PanelContainer combWin;
        VBoxContainer combList;

        void ToggleCombination()
        {
            if (combWin == null)
            {
                combWin = UiKit.Window(root, "Combinação (Basic Combination)", new Vector2(300, 120), 420, () => combWin.Visible = false);
                var sc = new ScrollContainer { CustomMinimumSize = new Vector2(400, 380), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
                combList = new VBoxContainer();
                combList.AddThemeConstantOverride("separation", 4);
                sc.AddChild(combList);
                UiKit.Body(combWin).AddChild(sc);
                combWin.Visible = false;
            }
            combWin.Visible = !combWin.Visible;
            if (combWin.Visible) { combWin.MoveToFront(); RefreshCombination(); }
        }

        public void RefreshCombination()
        {
            if (combWin == null || !combWin.Visible) return;
            foreach (var ch in combList.GetChildren()) ch.QueueFree();
            int lv = C.Skills.TryGetValue(Simulation.SkillCombination, out var l) ? l : 0;
            combList.AddChild(UiKit.Text(lv > 0 ? $"Basic Combination nível {lv}." : "Aprenda a skill Basic Combination (livro no Mercador de Variedades) para combinar itens.", 12, UiKit.Gold));
            int i = 0;
            foreach (var (r, can) in Sim.Combinations())
            {
                int idx = i++;
                var row = new HBoxContainer();
                var ii = Db.Item(r.In); var io = Db.Item(r.Out);
                var a = new TextureRect { Texture = UiKit.ItemIcon(ii), CustomMinimumSize = new Vector2(28, 28), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
                var b = new TextureRect { Texture = UiKit.ItemIcon(io), CustomMinimumSize = new Vector2(28, 28), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
                int have = C.Inventory.Count(x => x == r.In);
                var t = UiKit.Text($"{r.Count} × {ii?.Name} → {io?.Name}\n(nível {r.Level} da skill · você tem {have})", 11, lv >= r.Level ? Colors.White : new Color(0.55f, 0.55f, 0.55f));
                t.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                row.AddChild(a); row.AddChild(UiKit.Text("→", 12)); row.AddChild(b); row.AddChild(t);
                var go = UiKit.OrigButton("Combinar", () => { Act(Sim.CmdCombine(idx)); RefreshCombination(); }, new Vector2(80, 24));
                go.Disabled = !can;
                row.AddChild(go);
                combList.AddChild(row);
            }
        }
    }
}
