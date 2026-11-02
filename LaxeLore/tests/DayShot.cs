using System.Linq;
using System.Threading.Tasks;
using Godot;
using LaxeLore.Core.Model;

namespace LaxeLore.Tests
{
    /// <summary>Ciclo de dia e noite e clima: capturas em screenshots/dia_{mapa}_{hora}.png.
    /// Argumentos: id do mapa, horas separadas por vírgula, "chuva" para forçar chuva (com um trovão).</summary>
    public partial class DayShot : SceneTree
    {
        async Task Wait(float s) { ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < s * 1000) await ToSignal(this, SceneTree.SignalName.ProcessFrame); }
        public override void _Initialize() => CallDeferred(nameof(Run));
        async void Run()
        {
            await Wait(0.2f);
            var a = OS.GetCmdlineUserArgs();
            int map = a.Length > 0 ? int.Parse(a[0]) : 40002;
            var hours = (a.Length > 1 ? a[1] : "7,12,17,19,23").Split(',').Select(float.Parse).ToArray();
            bool chuva = a.Contains("chuva");
            var db = Game.I.Db;
            var c = Character.Create(db, "Dia", "woman", 6, db.Genders["woman"].Faces[0], db.Genders["woman"].Hairs[0]);
            c.MapId = map; c.X = -1; c.Z = -1;
            Game.I.Current = c;
            var w = GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate<WorldView>();
            Root.AddChild(w);
            await Wait(2f);
            w.Sim.GmInvisible = true;
            w.Weather.Force = chuva ? true : (bool?)false;
            w.Weather.ApplyNow();
            w.Rig.Dist = 12; w.Rig.Pitch = Mathf.DegToRad(-20);
            await Wait(0.5f);
            if (chuva) await Wait(3f);
            foreach (var h in hours)
            {
                w.SetHour(h);
                await Wait(0.7f);
                if (chuva && h == hours[0]) { w.Weather.Thunder(); await Wait(0.13f); }
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string n = $"dia_{map}_{(int)h:00}{(chuva ? "_chuva" : "")}";
                Root.GetViewport().GetTexture().GetImage().SavePng($"res://screenshots/{n}.png");
                GD.Print(w.Weather.Debug(), " cam ", w.Rig.Cam.GlobalPosition); GD.Print("shot ", n, " ", Hud.ClockText(w.Hour), " período ", w.PeriodNow, " clima ", w.Weather.Now, " dim ", w.WeatherDim);
            }
            Quit();
        }
    }
}
