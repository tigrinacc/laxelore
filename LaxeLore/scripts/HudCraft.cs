using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Coleta e criação no cliente: barra de coleta (INTER_COLLECT_GAGE_WINDOW) e janela de criação
    /// (INTER_CRAFTING_WINDOW), as duas do GameUI.UID de dez/2008 (data/ui2008.json).
    /// A janela original abre categorias em "sanfona"; aqui as listas são montadas pelo código
    /// com os botões e a moldura originais.
    /// </summary>
    public partial class Hud
    {
        public Control CraftWin;
        OrigView craftView, collectView;
        Control collectWin;
        Control collectClip;
        const float CollectX0 = 19, CollectW = 162;
        void SetCollect(float f) { if (collectClip != null) collectClip.Size = new Vector2(CollectX0 + CollectW * Mathf.Clamp(f, 0, 1), 25); }
        float collectT, collectLen;
        int craftCat, craftSel = -1;
        ScrollContainer craftScroll;
        VBoxContainer craftList, craftCats;
        public bool CraftOpen => CraftWin != null && CraftWin.Visible;

        static readonly string[] CraftCatNames = { "Elementos", "Materiais", "Armas", "Armaduras", "Acessórios", "Culinária" };

        void BuildCraft()
        {
            // ------------------------------------------------ barra de coleta
            collectView = OrigView.Build("INTER_COLLECT_GAGE_WINDOW");
            root.AddChild(collectView);
            collectWin = collectView.N("INTER_COLLECT_GAGE_WINDOW");
            if (collectWin != null)
            {
                // As peças da barra no GameUI.UID vêm com os recortes da prévia do editor (o preenchimento cortado em 133 px
                // e as texturas do fundo e do verde trocadas). Monta de novo com as quatro artes de 200×25: fundo preto,
                // preenchimento verde (área útil x 19..180, 162 px, como "gw" da barra), moldura dourada por cima e a contagem.
                var count = collectView.N("INTER_COLLECTING_COUNT_TEXT")?.GetParent() as Control;
                foreach (var ch in collectWin.GetChildren().OfType<Control>().ToList())
                    if (ch != count) { collectWin.RemoveChild(ch); ch.QueueFree(); }
                TextureRect Art(string f) => new TextureRect
                {
                    Texture = OrigUiDb.Tex($"2008/{f}"), Size = new Vector2(200, 25), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                collectWin.AddChild(Art("itemget_center_bg_02.tga"));
                collectClip = new Control { ClipContents = true, Size = new Vector2(CollectX0, 25), MouseFilter = Control.MouseFilterEnum.Ignore };
                collectClip.AddChild(Art("itemget_center_bg_04.tga"));
                collectWin.AddChild(collectClip);
                collectWin.AddChild(Art("itemget_center_bg_01.tga"));
                if (count != null) collectWin.MoveChild(count, -1);
                collectWin.Visible = false;
                Place(collectWin, false);
                Centered.Add(collectWin);
            }

            // ------------------------------------------------ janela de criação
            craftView = OrigView.Build("INTER_CRAFTING_WINDOW");
            root.AddChild(craftView);
            CraftWin = craftView.N("INTER_CRAFTING_WINDOW");
            if (CraftWin == null) return;
            CraftWin.Visible = false;
            craftView.SetText("INTER_CRAFT_TEXT", "Criação de itens");
            craftView.Show("INTER_CRAFTING_HELP_BUTTON", false);
            craftView.OnPress("INTER_CRAFTING_EXIT_BUTTON", () => { CraftWin.Visible = false; AfterWindowChange(); });
            foreach (var n in new[] { "INTER_CRAFTING_SCROLL_PAGE001", "INTER_CRAFTING_SCROLL_PAGE002", "INTER_CRAFTING_GROUP01_BAR", "INTER_CRAFTING_INFO_BAR",
                                      "INTER_CRAFTING_GROUP01_UP", "INTER_CRAFTING_GROUP01_DOWN" })
                craftView.Show(n, false);
            var catDef = OrigUiDb.Get("INTER_CRAFTING_BUTTON_01");
            var group = craftView.N("INTER_CRAFTING_GROUP") ?? CraftWin;
            craftCats = new VBoxContainer { Position = new Vector2(49, 72), Size = new Vector2(120, 375), MouseFilter = Control.MouseFilterEnum.Ignore };
            craftCats.AddThemeConstantOverride("separation", 6);
            group.AddChild(craftCats);
            for (int i = 0; i < CraftCatNames.Length; i++)
            {
                int k = i;
                var b = new UiButton { Def = catDef, CustomMinimumSize = new Vector2(114, 22), Size = new Vector2(114, 22) };
                b.Pressed += () => { Sfx.I?.Ui("click", 0.6f); craftCat = k; craftSel = -1; RefreshCraft(); craftScroll.ScrollVertical = 0; };
                AddCenteredLabel(b, CraftCatNames[i]);
                craftCats.AddChild(b);
            }
            craftScroll = new ScrollContainer
            {
                Position = new Vector2(181, 69), Size = new Vector2(196, 386), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            };
            group.AddChild(craftScroll);
            craftList = new VBoxContainer { CustomMinimumSize = new Vector2(193, 0) };
            craftList.AddThemeConstantOverride("separation", 4);
            craftScroll.AddChild(craftList);
            craftView.OnPress("INTER_CRAFTING_INFO_UP", () => craftScroll.ScrollVertical -= 60);
            craftView.OnPress("INTER_CRAFTING_INFO_DOWN", () => craftScroll.ScrollVertical += 60);
            // o original abre no meio (420, 112), em cima do inventário: aqui fica à esquerda dele
            CraftWin.Position = new Vector2(150, 112);
            Place(CraftWin, false);
            WireDragOn(craftView, CraftWin);
        }

        /// <summary>Arrasta a janela pelo fundo (a de 2008 não tem grupo *_DRAG_GROUP).</summary>
        static void WireDragOn(OrigView v, Control win)
        {
            bool dragging = false;
            win.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left) dragging = mb.Pressed && mb.Position.Y < 40;
                else if (e is InputEventMouseMotion mm && dragging) win.Position += mm.Relative;
            };
        }

        public void OpenCraft()
        {
            if (CraftWin == null) return;
            CloseNpcMode();
            craftSel = -1;
            CraftWin.Visible = true;
            InvWin.Visible = true;
            CraftWin.MoveToFront();
            RefreshCraft();
            RefreshInventory();
        }

        // ------------------------------------------------------------------ conteúdo
        abstract class CraftEntry { }
        sealed class RecipeEntry : CraftEntry { public RecipeDef R; }
        sealed class NoteEntry : CraftEntry { public string Title, Text; }

        List<CraftEntry> CraftEntries(int cat)
        {
            var outp = new List<CraftEntry>();
            string Slot(RecipeDef r) => Db.Item(r.Result)?.Slot ?? "";
            switch (cat)
            {
                case 0:
                    outp.AddRange(Db.Recipes.Values.Where(r => r.IsTechnique).OrderBy(r => r.Id).Select(r => new RecipeEntry { R = r }));
                    outp.Add(new NoteEntry
                    {
                        Title = "Como decompor",
                        Text = "Com esta janela aberta, clique com o botão direito num equipamento do inventário para decompô-lo em pós de elemento. "
                             + "Clique num fragmento para desfazê-lo em 100 pós.",
                    });
                    outp.AddRange(Db.RecipesOf("elements").Where(r => !r.IsTechnique).Select(r => new RecipeEntry { R = r }));
                    break;
                case 1: outp.AddRange(Db.RecipesOf("materials").Select(r => new RecipeEntry { R = r })); break;
                case 2: outp.AddRange(Db.RecipesOf("equipment").Where(r => Slot(r) == "weapon").Select(r => new RecipeEntry { R = r })); break;
                case 3: outp.AddRange(Db.RecipesOf("equipment").Where(r => Slot(r) is "body" or "arms" or "feet" or "head" or "shield").Select(r => new RecipeEntry { R = r })); break;
                case 4: outp.AddRange(Db.RecipesOf("equipment").Where(r => Slot(r) is not ("weapon" or "body" or "arms" or "feet" or "head" or "shield")).Select(r => new RecipeEntry { R = r })); break;
                case 5: outp.AddRange(Db.RecipesOf("cooking").Select(r => new RecipeEntry { R = r })); break;
            }
            return outp;
        }

        string EntryTitle(CraftEntry e) => e switch
        {
            RecipeEntry re when re.R.IsTechnique => Simulation.TechName(re.R),
            RecipeEntry re => re.R.Name,
            NoteEntry n => n.Title,
            _ => "",
        };

        public void RefreshCraft()
        {
            if (!CraftOpen || craftList == null) return;
            for (int i = 0; i < craftCats.GetChildCount(); i++)
                if (craftCats.GetChild(i) is UiButton b) { b.ToggleMode = true; b.SetPressedNoSignal(i == craftCat); b.QueueRedraw(); }
            foreach (var c in craftList.GetChildren()) { craftList.RemoveChild(c); c.QueueFree(); }
            var rowDef = OrigUiDb.Get("INTER_CRAFTING_DETAIL_BUTTON_001");
            var entries = CraftEntries(craftCat);
            for (int i = 0; i < entries.Count; i++)
            {
                int k = i;
                var e = entries[i];
                var row = new UiButton { Def = rowDef, CustomMinimumSize = new Vector2(193, 22) };
                row.Pressed += () => { Sfx.I?.Ui("click", 0.6f); craftSel = craftSel == k ? -1 : k; RefreshCraft(); };
                var lbl = new Label
                {
                    Text = EntryTitle(e), Position = new Vector2(8, 0), Size = new Vector2(150, 22), VerticalAlignment = VerticalAlignment.Center,
                    ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                UiKit.Style(lbl, 12, RowColor(e));
                row.AddChild(lbl);
                if (e is RecipeEntry re2 && !re2.R.IsTechnique && Db.Item(re2.R.Result) is ItemDef ri && ri.ReqLevel > 0)
                {
                    var lv = new Label { Text = $"Nv {ri.ReqLevel}", Position = new Vector2(150, 0), Size = new Vector2(38, 22), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore };
                    UiKit.Style(lv, 11, new Color(0.7f, 0.7f, 0.7f));
                    row.AddChild(lv);
                }
                craftList.AddChild(row);
                if (k == craftSel) craftList.AddChild(CraftDetail(e));
            }
        }

        Color RowColor(CraftEntry e)
        {
            if (e is NoteEntry) return new Color(0.62f, 0.79f, 0.94f);
            var r = ((RecipeEntry)e).R;
            if (r.IsTechnique) return C.CraftTechs.Contains(r.Id) ? new Color(0.55f, 0.85f, 0.55f) : UiKit.Gold;
            return Sim.CanCraft(r) == "" ? new Color(0.55f, 0.95f, 0.55f) : new Color(0.85f, 0.85f, 0.85f);
        }

        Control CraftDetail(CraftEntry e)
        {
            var box = new VBoxContainer { CustomMinimumSize = new Vector2(187, 0) };
            box.AddThemeConstantOverride("separation", 2);
            var pad = new MarginContainer();
            pad.AddThemeConstantOverride("margin_left", 6);
            pad.AddThemeConstantOverride("margin_right", 4);
            pad.AddThemeConstantOverride("margin_bottom", 6);
            pad.AddChild(box);
            Label Line(string t, Color? col = null, int size = 12)
            {
                var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(180, 0) };
                UiKit.Style(l, size, col ?? new Color(0.85f, 0.85f, 0.85f));
                box.AddChild(l);
                return l;
            }
            if (e is NoteEntry n) { Line(n.Text); return pad; }
            var r = ((RecipeEntry)e).R;
            if (r.IsTechnique)
            {
                Line(r.Group == "decompose" ? $"Decompõe equipamentos até o nível {r.MaxItemLevel} em pós de elemento."
                     : r.Id == 80201 ? "Junta 100 pós de um elemento num fragmento (receitas abaixo)."
                     : "Desfaz um fragmento de elemento em 100 pós.");
                if (C.CraftTechs.Contains(r.Id)) Line("Técnica aprendida.", new Color(0.55f, 0.85f, 0.55f));
                else
                {
                    string why = Sim.CanLearnTech(r);
                    var b = UiKit.OrigButton($"Aprender ({r.Gold} de ouro)", () => { Sim.CmdLearnTech(r.Id); RefreshCraft(); }, new Vector2(170, 24));
                    b.Disabled = why != "";
                    b.TooltipText = why;
                    box.AddChild(b);
                    if (why != "") Line(why, new Color(1f, 0.55f, 0.45f), 11);
                }
                return pad;
            }
            var it = Db.Item(r.Result);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 6);
            var icon = new TextureRect { Texture = UiKit.ItemIcon(it), CustomMinimumSize = new Vector2(32, 32), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TooltipText = it != null ? RichTip.Plain(UiKit.ItemTooltip(it)) : "" };
            head.AddChild(icon);
            var hl = new Label { Text = it?.Name ?? r.Name, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(140, 0), VerticalAlignment = VerticalAlignment.Center };
            UiKit.Style(hl, 13, UiKit.Gold);
            head.AddChild(hl);
            box.AddChild(head);
            if (!string.IsNullOrEmpty(it?.Desc)) Line(it.Desc, new Color(0.7f, 0.75f, 0.8f), 11);
            if (r.Level > 0) Line($"Nível exigido: {r.Level}", C.Level >= r.Level ? null : new Color(1f, 0.55f, 0.45f));
            Line("Materiais:", new Color(0.62f, 0.79f, 0.94f));
            foreach (var (item, count) in r.Materials)
            {
                int have = Sim.CountItem(item);
                var ml = new HBoxContainer();
                ml.AddThemeConstantOverride("separation", 4);
                var mi = Db.Item(item);
                ml.AddChild(new TextureRect { Texture = UiKit.ItemIcon(mi), CustomMinimumSize = new Vector2(20, 20), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TooltipText = mi != null ? RichTip.Plain(UiKit.ItemTooltip(mi)) : "" });
                var t = new Label { Text = $"{mi?.Name ?? item}  {have}/{count}", VerticalAlignment = VerticalAlignment.Center };
                UiKit.Style(t, 12, have >= count ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.55f, 0.45f));
                ml.AddChild(t);
                box.AddChild(ml);
            }
            if (r.Gold > 0) Line($"Custo: {r.Gold} de ouro", C.Gold >= r.Gold ? UiKit.Gold : new Color(1f, 0.55f, 0.45f));
            string why2 = Sim.CanCraft(r);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var cb = UiKit.OrigButton("Criar", () => { Sim.CmdCraft(r.Id); RefreshCraft(); }, new Vector2(80, 24));
            cb.Disabled = why2 != "";
            cb.TooltipText = why2;
            row.AddChild(cb);
            if (r.Materials.Count > 0)
            {
                int most = r.Materials.Min(m => Sim.CountItem(m.item) / m.count);
                if (r.Gold > 0) most = (int)System.Math.Min(most, C.Gold / r.Gold);
                if (most > 1)
                {
                    int times = System.Math.Min(most, 10);
                    var mb = UiKit.OrigButton($"Criar x{times}", () => { Sim.CmdCraft(r.Id, times); RefreshCraft(); }, new Vector2(90, 24));
                    mb.Disabled = Sim.CanCraft(r, times) != "";
                    row.AddChild(mb);
                }
            }
            box.AddChild(row);
            if (why2 != "") Line(why2, new Color(1f, 0.55f, 0.45f), 11);
            return pad;
        }

        /// <summary>Botão direito no inventário com a janela de criação aberta: decompor equipamento / desfazer fragmento.</summary>
        bool CraftBagAction(int i)
        {
            if (!CraftOpen || i >= C.Inventory.Count) return false;
            var it = Db.Item(C.Inventory[i]);
            if (it == null) return false;
            if (it.IsEquip)
            {
                Msg.Confirm($"Decompor {it.Name}?", () => { Sim.CmdDecompose(i); RefreshCraft(); });
                return true;
            }
            if (it.Id.StartsWith("5310") && it.Id.EndsWith("2"))
            {
                Msg.Confirm($"Desfazer {it.Name} em 100 pós?", () => { Sim.CmdSplitFragment(i); RefreshCraft(); });
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ coleta
        public void CollectEvent(SimEvent ev)
        {
            if (collectWin == null || ev.Entity != Sim.Player?.Id) return;
            if (ev.Value > 0)
            {
                collectLen = ev.Value / 1000f; collectT = 0;
                collectWin.Visible = true;
                collectWin.MoveToFront();
                SetCollect(0);
            }
            else
            {
                collectWin.Visible = false;
                if (ev.Value < 0 && ev.Text != "") Log(ev.Text);
            }
        }

        void TickCollect(float dt)
        {
            if (collectWin == null || !collectWin.Visible) return;
            collectT += dt;
            float f = collectLen > 0 ? collectT / collectLen : 1;
            SetCollect(f);
            collectView.SetText("INTER_COLLECTING_COUNT_TEXT", Mathf.Max(0, Mathf.CeilToInt(collectLen - collectT)).ToString());
        }
    }
}
