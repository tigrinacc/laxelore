using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;
using LaxeLore.Core.World;

namespace LaxeLore.Tests
{
    /// <summary>Conversa com vários NPCs (enquadramento da câmera). -s tests/NpcTalkShot.cs -- mapa [n]. screenshots/talk_*.png</summary>
    public partial class NpcTalkShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int map = a.Length > 0 ? int.Parse(a[0]) : 40006;
            int count = a.Length > 1 ? int.Parse(a[1]) : 12;
            var db = Game.I.Db;
            var g = db.Genders["man"];
            var c = Character.Create(db, "Fala", "man", 1, g.Faces[0], g.Hairs[0]);
            c.MapId = map; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            var sim = w.Sim; var p = sim.Player;
            string only = a.Length > 2 ? a[2] : "";
            var npcs = sim.Entities.Values.OfType<NpcEntity>().Where(n => only == "quest" ? sim.QuestsAt(n.Def.Id).Count > 0
                       : only.StartsWith("nome:") ? only.Substring(5).Split(',').Any(x => n.Def.Name.Contains(x))
                       : (n.Def.Role != "" || n.Def.Shop.Count > 0) && (only == "" || only.Split(',').Contains(n.Def.Role))).Take(count).ToList();
            int k = 0;
            foreach (var n in npcs)
            {
                p.X = n.X + Mathf.Sin(n.Facing) * 1.5f; p.Z = n.Z + Mathf.Cos(n.Facing) * 1.5f; p.Y = w.Grid.HeightAt(p.X, p.Z);
                w.Hud.ShowNpc(n);
                await Wait(1.6f);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/talk_{k:00}.png");
                GD.Print($"talk_{k:00}: {n.Def.Name} <{n.Def.Title}> role={n.Def.Role} h={w.HeightOfEntity(n.Id):0.00} vis={w.VisualHeight(n.Id):0.00}");
                w.Hud.CloseAll();
                await Wait(0.4f);
                k++;
            }
            Quit();
        }
    }
}
