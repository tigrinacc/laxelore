using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Rules;

namespace LaxeLore
{
    /// <summary>
    /// Refinamento no cliente: janela INTER_ITEM_AGING_WINDOW do GameUI.UID de 2008 (no Christopher, em Mioden).
    /// Espaço 1: o item (arrastar do inventário/equipamento ou botão direito). Espaço 2: a pedra, que escolhe o
    /// tipo (Obsidiana ataque, Opala mágico, Topázio defesa, Granatas HP, Água-marinha MP). Abaixo, os acessórios
    /// que o refino gasta e o custo.
    /// </summary>
    public partial class Hud
    {
        public Control AgingWin;
        OrigView agingView;
        string agingRef;        // "inv:3" ou "equip:weapon"
        int agingType;
        /// <summary>PROJETO: gema de refino escolhida (botão direito na gema com a janela aberta); null = nenhuma.</summary>
        string agingGem;
        public bool AgingOpen => AgingWin != null && AgingWin.Visible;
        OrigView agingResView;
        public Control AgingResWin;

        static string RefineBadge(string id)
        {
            int lv = Intensify.Parse(id).level;
            return lv > 0 ? "+" + lv : "";
        }

        string RefineLine(string id)
        {
            var d = Intensify.Describe(Db, id);
            return d == "" ? "" : "\n" + d;
        }

        void BuildAging()
        {
            agingView = OrigView.Build("INTER_ITEM_AGING_WINDOW");
            root.AddChild(agingView);
            AgingWin = agingView.N("INTER_ITEM_AGING_WINDOW");
            if (AgingWin == null) return;
            AgingWin.Visible = false;
            agingView.SetText("INTER_ITEM_AGING_TEXT", "Refinar item");
            agingView.SetText("INTER_ITEM_AGING_TEXT_01", "Item e pedra");
            agingView.SetText("INTER_ITEM_AGING_TEXT_02", "Materiais");
            agingView.SetText("INTER_ITEM_AGING_YES_TEXT", "Refinar");
            agingView.SetText("INTER_ITEM_AGING_NO_TEXT", "Fechar");
            agingView.Show("INTER_ITME_AGING_HELP_BUTTON", false);
            foreach (var l in agingView.All("INTER_NEW_TEXT").OfType<Label>()) if (l.GetParent()?.Name.ToString().StartsWith("INTER_AGING_MONEY_IMAGE") == true) l.Text = "Custo"; else if (l.GetParent() is UiSlot) l.Text = "";
            agingView.OnPress("INTER_ITEM_AGING_EXIT_BUTTON", CloseAging);
            agingView.OnPress("INTER_ITEM_AGING_NO_BUTTON", CloseAging);
            agingView.OnPress("INTER_ITEM_AGING_YES_BUTTON", DoAging);
            agingView.OnPress("INTER_ITEM_AGING_BUTTON", DoAging);
            if (agingView.N<UiSlot>("INTER_ITME_AGING_SLOT_01") is UiSlot s1)
            {
                s1.Accepts = d => (d.StartsWith("inv:") || d.StartsWith("equip:")) && Intensify.TypesFor(RefItem(d)).Count > 0;
                s1.Dropped = d => SetAgingItem(d);
                s1.RightClick += _ => { agingRef = null; RefreshAging(); };
            }
            if (agingView.N<UiSlot>("INTER_ITME_AGING_SLOT_02") is UiSlot s2)
            {
                s2.Accepts = d => d.StartsWith("inv:") && StoneType(InvItem(d)?.Id) > 0;
                s2.Dropped = d => { agingType = StoneType(InvItem(d)?.Id); RefreshAging(); };
                // clicar na pedra troca o tipo (armaduras aceitam defesa, HP e MP)
                s2.LeftClick += _ => CycleAgingType();
                s2.RightClick += _ => CycleAgingType();
            }
            foreach (var n in new[] { "INTER_GAM_TYPE_TEXT_01", "INTER_GAM_TYPE_TEXT_02", "INTER_GAM_COUNT_TEXT_01", "INTER_GAM_COUNT_TEXT_02" })
                foreach (var l in agingView.All(n).OfType<Label>()) { l.Size = new Vector2(120, l.Size.Y); l.HorizontalAlignment = HorizontalAlignment.Left; }
            foreach (var n in new[] { "INTER_AGING_INFO_TEXT", "INTER_AGING_INFO_TEXT_02" })
                foreach (var l in agingView.All(n).OfType<Label>()) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            // resultado do refino (INTER_ITME_AGING_SUCCESS_WINDOW de 2008): o item, o que mudou e "refinar de novo?"
            agingResView = OrigView.Build("INTER_ITME_AGING_SUCCESS_WINDOW");
            root.AddChild(agingResView);
            AgingResWin = agingResView.N("INTER_ITME_AGING_SUCCESS_WINDOW");
            if (AgingResWin != null)
            {
                AgingResWin.Visible = false;
                agingResView.SetText("INTER_AGING_AGAIN_YES_TEXT", "Sim");
                agingResView.SetText("INTER_AGING_AGING_NO_TEXT", "Fechar");
                agingResView.OnPress("INTER_AGING_AGAIN_YES_BUTTON", () => { AgingResWin.Visible = false; DoAging(); });
                agingResView.OnPress("INTER_AGING_AGING_NO_BUTTON", () => AgingResWin.Visible = false);
                foreach (var n in new[] { "INTER_AGING_ITEM_ATTRIBUTE_TEXT", "INTER_AGING_ITEM_ATTACK_TEXT", "INTER_AGING_ITEM_MAGIC_TEXT" })
                    foreach (var l in agingResView.All(n).OfType<Label>()) { l.Size = new Vector2(300, l.Size.Y); l.HorizontalAlignment = HorizontalAlignment.Left; }
                WireDragOn(agingResView, AgingResWin);
            }
            AgingWin.Position = new Vector2(230, 96);   // à esquerda do inventário
            Place(AgingWin, false);
            WireDragOn(agingView, AgingWin);
        }

        ItemDef RefItem(string where)
        {
            if (where == null) return null;
            if (where.StartsWith("inv:") && int.TryParse(where.Substring(4), out int i) && i < C.Inventory.Count) return Db.Item(C.Inventory[i]);
            if (where.StartsWith("equip:") && C.Equip.TryGetValue(where.Substring(6), out var e)) return Db.Item(e);
            return null;
        }

        string RefId(string where)
        {
            if (where == null) return null;
            if (where.StartsWith("inv:") && int.TryParse(where.Substring(4), out int i) && i < C.Inventory.Count) return C.Inventory[i];
            if (where.StartsWith("equip:") && C.Equip.TryGetValue(where.Substring(6), out var e)) return e;
            return null;
        }

        /// <summary>Pedra de refino → tipo (5151 0xx ataque, 1xx mágico, 2xx defesa, 3xx HP, 4xx MP).</summary>
        static int StoneType(string id) => id != null && id.Length == 7 && id.StartsWith("5151") ? (id[4] - '0') + 1 : 0;

        void SetAgingItem(string where)
        {
            var it = RefItem(where);
            var types = Intensify.TypesFor(it);
            if (types.Count == 0) { Log($"{it?.Name}: não dá para refinar."); return; }
            agingRef = where;
            var (_, lv, ty) = Intensify.Parse(RefId(where));
            agingType = lv > 0 ? ty : (types.Contains(agingType) ? agingType : types[0]);
            RefreshAging();
        }

        void CycleAgingType()
        {
            var it = RefItem(agingRef);
            var types = Intensify.TypesFor(it);
            if (types.Count < 2 || Intensify.Parse(RefId(agingRef)).level > 0) return;
            agingType = types[(types.IndexOf(agingType) + 1) % types.Count];
            RefreshAging();
        }

        public void OpenAging()
        {
            if (AgingWin == null) return;
            CloseNpcMode();
            agingRef = null;
            AgingWin.Visible = true;
            InvWin.Visible = true;
            AgingWin.MoveToFront();
            RefreshAging();
            RefreshInventory();
        }

        void CloseAging()
        {
            AgingWin.Visible = false;
            if (AgingResWin != null) AgingResWin.Visible = false;
            AfterWindowChange();
        }

        bool AgingBagAction(int i)
        {
            if (!AgingOpen || i >= C.Inventory.Count) return false;
            var id = C.Inventory[i];
            int st = StoneType(id);
            if (st > 0) { agingType = st; RefreshAging(); return true; }
            if (Db.Item(id) is ItemDef gi && gi.GemType != "") { agingGem = agingGem == id ? null : id; RefreshAging(); return true; }
            if (Intensify.TypesFor(Db.Item(id)).Count > 0) { SetAgingItem("inv:" + i); return true; }
            return false;
        }

        void DoAging()
        {
            if (agingRef == null) { Log("Refino: ponha um item no primeiro espaço."); return; }
            var id = RefId(agingRef);
            var bid = Intensify.Parse(id).baseId;
            var res = Sim.CmdIntensify(agingRef, agingType, null, agingGem);
            if (agingGem != null && Sim.CountItem(agingGem) < 1) agingGem = null;
            // o item pode ter mudado de lugar (os materiais saíram do inventário): procura de novo
            if (agingRef.StartsWith("inv:"))
            {
                int j = C.Inventory.FindIndex(x => Intensify.Parse(x).baseId == bid && x != id);
                if (j < 0) j = C.Inventory.FindIndex(x => x == id || Intensify.Parse(x).baseId == bid);
                agingRef = j >= 0 ? "inv:" + j : null;
            }
            if (res == "" || res == "falhou") { Sfx.I?.Ui(res == "" ? "levelup" : "click", 1f); ShowAgingResult(); }
            RefreshAging();
        }

        void ShowAgingResult()
        {
            if (AgingResWin == null) return;
            var r = Sim.LastRefine;
            var it = Db.Item(r.baseId);
            string tname = Db.RefineTypes.TryGetValue(r.type, out var rt) ? rt.Name : "";
            agingResView.SetText("INTER_AGING_SUCCESS_ITEMNAME_TEXT", r.ok ? $"Sucesso! {it?.Name} +{r.to}" : r.to < 0 ? $"{it?.Name} se desfez..." : $"Falhou: {it?.Name} {(r.to > 0 ? "+" + r.to : "sem refino")}");
            agingResView.SetText("INTER_AGING_ITEM_ATTRIBUTE_TEXT", $"Refino: {tname}");
            agingResView.SetText("INTER_AGING_ITEM_ATTACK_TEXT", r.to < 0 ? "O item foi perdido." : $"Nível: +{r.from} → +{r.to}");
            agingResView.SetText("INTER_AGING_ITEM_MAGIC_TEXT", r.to > 0 ? Intensify.Describe(Db, Intensify.Make(r.baseId, r.to, r.type)).Replace($"Refino +{r.to} ({tname}): ", "") : "");
            bool again = agingRef != null && r.to >= 0 && r.to < Intensify.MaxLevel;
            agingResView.SetText("INTER_ITEM_AGING_AGAIN_TEXT", again ? "Refinar de novo?" : "");
            agingResView.Show("INTER_AGING_AGAIN_YES_BUTTON", again);
            if (agingResView.N<TextureRect>("INTER_AGING_SUCCESS_ITEM_IMAGE") is TextureRect img)
            {
                img.Texture = UiKit.ItemIcon(it);
                img.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                img.Modulate = r.to < 0 ? new Color(1, 0.4f, 0.4f, 0.5f) : Colors.White;
            }
            AgingResWin.Visible = true;
            AgingResWin.MoveToFront();
        }

        public void RefreshAging()
        {
            if (!AgingOpen) return;
            var id = RefId(agingRef);
            var it = Db.Item(id);
            if (it == null) agingRef = null;
            var s1 = agingView.N<UiSlot>("INTER_ITME_AGING_SLOT_01");
            var s2 = agingView.N<UiSlot>("INTER_ITME_AGING_SLOT_02");
            if (s1 != null)
            {
                s1.Icon = UiKit.ItemIcon(it); s1.Badge = RefineBadge(id);
                s1.TooltipText = it != null ? UiKit.ItemTooltip(it, id) + UiKit.Hint("(botão direito: tirar)") : "Arraste aqui o item a refinar";
                s1.QueueRedraw();
            }
            if (agingGem != null && Sim.CountItem(agingGem) < 1) agingGem = null;
            var next = it != null ? Sim.RefineNext(agingRef, agingType, agingGem) : default;
            string stone = next.mats?.FirstOrDefault().item;
            if (s2 != null)
            {
                var sd = Db.Item(stone ?? (agingType > 0 ? $"5151{agingType - 1}01" : null));
                s2.Icon = UiKit.ItemIcon(sd);
                s2.Badge = "";
                s2.Dim = stone != null && Sim.CountItem(stone) < 1;
                s2.TooltipText = $"Tipo de refino: {(Db.RefineTypes.TryGetValue(agingType, out var rt) ? rt.Name : "—")}" + (Intensify.TypesFor(it).Count > 1 ? "\n(clique para trocar o tipo)" : "");
                s2.QueueRedraw();
            }
            var mats = next.mats?.Skip(1).ToList() ?? new System.Collections.Generic.List<(string item, int count)>();
            for (int g = 0; g < 2; g++)
            {
                var slot = agingView.N<UiSlot>($"INTER_AGING_SOURCE_SLOT_0{g + 1}");
                bool has = g < mats.Count;
                var md = has ? Db.Item(mats[g].item) : null;
                if (slot != null) { slot.Icon = UiKit.ItemIcon(md); slot.Dim = has && Sim.CountItem(mats[g].item) < mats[g].count; slot.TooltipText = md != null ? UiKit.ItemTooltip(md) : ""; slot.QueueRedraw(); }
                agingView.SetText($"INTER_GAM_TYPE_TEXT_0{g + 1}", has ? md?.Name : "");
                agingView.SetText($"INTER_GAM_COUNT_TEXT_0{g + 1}", has ? $"{Sim.CountItem(mats[g].item)}/{mats[g].count}" : "");
                agingView.SetText($"INTER_GAM_TYPE_TEXT_0{g + 3}", "");
                agingView.SetText($"INTER_GAM_COUNT_TEXT_0{g + 3}", "");
            }
            // gema (PROJETO): na linha de baixo dos materiais
            var gemDef = Db.Item(agingGem);
            agingView.SetText("INTER_GAM_TYPE_TEXT_03", gemDef != null ? $"Gema: {gemDef.Name}" : "Gema: botão direito numa gema");
            agingView.SetText("INTER_GAM_COUNT_TEXT_03", gemDef != null ? $"{Sim.CountItem(agingGem)}/1" : "");
            agingView.SetText("INTER_ITEM_AGING_MONEY_TEXT", next.mats != null ? $"{next.gold} (você: {C.Gold})" : "");
            int lv = Intensify.Parse(id).level;
            agingView.SetText("INTER_AGING_INFO_TEXT", it == null
                ? "Arraste uma arma ou armadura para o primeiro espaço, ou clique nela com o botão direito."
                : $"{it.Name} +{lv} → +{lv + 1}   ({(Db.RefineTypes.TryGetValue(agingType, out var t2) ? t2.Name : "")})");
            agingView.SetText("INTER_AGING_INFO_TEXT_02", it == null ? "" : next.mats == null ? next.why
                : next.why != "" ? $"Chance {next.chance}%. {char.ToUpper(next.why[0]) + next.why.Substring(1)}." : $"Chance de sucesso: {next.chance}%. " + (lv >= 8 ? "Se falhar, perde 1 ou 2 níveis ou o item se desfaz!" : lv >= 6 ? "Se falhar, perde 1 ou 2 níveis." : next.chance < 100 ? "Se falhar, perde 1 nível." : ""));
            if (agingView.N<BaseButton>("INTER_ITEM_AGING_YES_BUTTON") is BaseButton yb) yb.Disabled = it == null || next.mats == null || next.why != "";
        }
    }
}
