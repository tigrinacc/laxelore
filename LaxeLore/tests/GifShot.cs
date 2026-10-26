using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.Rules;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>
    /// Quadros para os GIFs da documentação: skills (Tornado, Arrow Shower, Fire Ball, Grand Heal), espada +11 com brilho
    /// girando, combate contra elite nas Catacumbas. Salva screenshots/gif/&lt;nome&gt;_NNN.png (depois vira GIF).
    /// </summary>
    public partial class GifShot : SceneTree
    {
        async Task Frame() => await ToSignal(this, SceneTree.SignalName.ProcessFrame);
        // rodar com --fixed-fps 15: cada quadro = 1/15 s de jogo, por mais lento que seja desenhar
        const int Fps = 15;
        async Task Wait(float s) { for (int i = 0; i < (int)(s * Fps); i++) await Frame(); }
        public override void _Initialize() => CallDeferred(nameof(Run));

        async Task Record(string name, float seconds, System.Action<float> each = null)
        {
            DirAccess.MakeDirRecursiveAbsolute("res://screenshots/gif");
            int total = (int)(seconds * Fps), n = 0;
            for (int i = 0; i < total; i++)
            {
                each?.Invoke((float)i / total);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/gif/{name}_{n++:000}.png");
                await Frame();
            }
            GD.Print($"  {name}: {n} quadros");
        }

        async void Run()
        {
            try { await Body(); }
            catch (System.Exception e) { GD.PrintErr(e.ToString()); }
            Quit();
        }

        async Task<WorldView> World(Character c, bool hud = false)
        {
            foreach (var old in Root.GetChildren().OfType<WorldView>()) old.QueueFree();
            await Wait(0.3f);
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2.5f);
            w.Hud.Visible = hud;
            return w;
        }

        Character Full(int cls, string gender, int map, float x, float z)
        {
            var db = Game.I.Db; var g = db.Genders[gender];
            var c = Character.Create(db, "Doc" + cls, gender, cls, g.Faces[1], g.Hairs[2], 3);
            FullCharacter.Apply(db, c);
            c.MapId = map; c.X = x; c.Z = z;
            return c;
        }

        async Task SkillGif(string name, int cls, string gender, int skillId)
        {
            var db = Game.I.Db;
            var map = db.Maps[40002];
            var zone = map.Spawns.First(z => db.Monsters[z.MonsterId].Level >= 14 && db.Monsters[z.MonsterId].Scale <= 1.2f);
            var c = Full(cls, gender, 40002, (zone.X1 + zone.X2) / 2, (zone.Z1 + zone.Z2) / 2);
            var s = db.Skills[skillId];
            if (s.Is2008 && !Formulas.WeaponOk(s.WeaponMask, c.Weapon(db), null))
            {
                var w2 = db.Items.Values.Where(i => i.Slot == "weapon" && i.Model != "" && i.ReqLevel <= c.Level && Formulas.WeaponOk(s.WeaponMask, i, null)).OrderByDescending(i => i.ReqLevel).First();
                c.Equip["weapon"] = w2.Id; if (w2.TwoHanded) c.Equip.Remove("shield");
            }
            var w = await World(c);
            var sim = w.Sim; var p = sim.Player;
            sim.GmInvisible = true; p.God = true;
            var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Def.Scale <= 1.2f).OrderBy(m => m.Dist(p)).First();
            p.X = mon.X + 2.0f; p.Z = mon.Z + 0.5f; p.Y = w.Grid.HeightAt(p.X, p.Z);
            p.Facing = Mathf.Atan2(mon.X - p.X, mon.Z - p.Z);
            // câmera atrás e um pouco ao lado do personagem, olhando para o monstro
            w.Rig.Dist = 5.5f; w.Rig.Pitch = Mathf.DegToRad(-24); w.Rig.Yaw = p.Facing + Mathf.Pi - 0.6f;
            await Wait(1.0f);
            if (s.Type == "heal") { p.Hp = p.Sheet.MaxHp * 0.4f; sim.CmdSkill(skillId, 0); }
            else sim.CmdSkill(skillId, mon.Id);
            await Record(name, 2.6f);
        }

        async Task Body()
        {
            var db = Game.I.Db;
            await Wait(0.3f);
            await SkillGif("skill_tornado", 3, "man", 10407);
            await SkillGif("skill_arrowshower", 4, "woman", 10506);
            await SkillGif("skill_fireball", 7, "man", 10801);
            await SkillGif("skill_grandheal", 8, "woman", 10908);

            // espada +11 com o brilho do refino, câmera girando
            {
                var c = Full(1, "man", 40006, -1, -1);
                c.Equip["weapon"] = Intensify.Make("1111208", 11, 1);
                c.Equip.Remove("shield");
                var w = await World(c);
                w.Sim.GmInvisible = true;
                w.Rig.Dist = 3.0f; w.Rig.Pitch = Mathf.DegToRad(-8);
                float y0 = w.Rig.Yaw;
                await Wait(1.0f);
                await Record("refino_brilho", 3.5f, k => w.Rig.Yaw = y0 + k * Mathf.Tau);
            }

            // combate contra elite nas Catacumbas com o machado de nível alto
            {
                var c = Full(1, "man", 40004, -1, -1);
                c.Level = 80;
                c.Equip.Clear();
                foreach (var id in FullCharacter.BestGear(db, db.Classes[1], 80)) c.Equip[db.Item(id).Slot] = id;
                var w = await World(c, true);
                var sim = w.Sim; var p = sim.Player; p.God = true;
                var mon = sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead).OrderBy(m => m.Dist(p)).First();
                p.X = mon.X + 2.0f; p.Z = mon.Z; p.Y = w.Grid.HeightAt(p.X, p.Z);
                w.Rig.Dist = 6.5f; w.Rig.Pitch = Mathf.DegToRad(-22);
                await Wait(0.8f);
                w.Select(mon);
                sim.CmdAttack(mon.Id);
                await Record("elite_catacumbas", 4.0f);
            }
        }
    }
}
