using System;
using Godot;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: clima. Em qualquer mapa aberto pode chover: o tempo é sorteado em blocos de 7 minutos a partir do
    /// relógio do sistema e do mapa (todos os jogadores veem o mesmo), com chuva que segue a câmera, céu mais escuro
    /// e trovões discretos de vez em quando: um clarão fraco, um raio fino longe do jogador e o ronco depois.
    ///
    /// Os mapas de grind final (zonas de nível alto: Infernal, Furiosa, Catacumbas, cavernas e passagens dos
    /// espíritos) têm um clima próprio: céu e névoa avermelhados, brasas e cinzas caindo sempre e raios vermelhos.
    /// </summary>
    public partial class Weather : Node3D
    {
        public enum Kind { Clear, Rain, Cursed }
        WorldView W;
        CpuParticles3D rain; GpuParticles3D ash; StandardMaterial3D rainMat;
        AudioStreamPlayer rainSfx;
        float amount, want, thunderT = 8, flash, checkT;
        public Kind Now { get; private set; } = Kind.Clear;
        /// <summary>Testes: força chuva (true), céu limpo (false) ou o sorteio (null).</summary>
        public bool? Force;
        readonly RandomNumberGenerator rng = new RandomNumberGenerator();
        bool cursed, indoor;

        const double Block = 420;   // 7 min

        /// <summary>Som de assets/sound/ambient (importado; se ainda não foi importado, lê o .wav direto).</summary>
        static AudioStream Wav(string name)
        {
            string p = $"res://assets/sound/ambient/{name}.wav";
            if (ResourceLoader.Exists(p)) return GD.Load<AudioStream>(p);
            return FileAccess.FileExists(p) ? AudioStreamWav.LoadFromFile(ProjectSettings.GlobalizePath(p)) : null;
        }

        public void Setup(WorldView w)
        {
            W = w;
            rng.Randomize();
            var m = w.Sim.Map;
            cursed = m.HighZone;
            // masmorras fechadas (Catacumbas, cavernas, passagens): sem chuva nem céu, mas o clima próprio vale
            string f = (m.Folder ?? "").ToLowerInvariant();
            indoor = f.Contains("catacomb") || f.Contains("cave") || f.Contains("passage");
            if (cursed) BuildAsh(); else if (!indoor) BuildRain();
            rainSfx = new AudioStreamPlayer { Bus = "Fx", VolumeDb = -80, Autoplay = false };
            if (Wav("rain_loop") is AudioStreamWav wav)
            {
                wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate);
                rainSfx.Stream = wav;
            }
            AddChild(rainSfx);
            if (cursed)
            {
                Now = Kind.Cursed;
                W.WeatherFog = new Color(0.32f, 0.09f, 0.08f);
                W.WeatherCursed = true;
                if (W.sky != null) W.sky.Tint = new Color(1f, 0.42f, 0.36f);
            }
            checkT = 0;
            Decide();
            amount = want;
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> tex = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static Texture2D Streak()
        {
            if (tex.TryGetValue("s", out var t)) return t;
            var g = new Gradient(); g.SetColor(0, new Color(1, 1, 1, 0)); g.SetColor(1, new Color(1, 1, 1, 0)); g.AddPoint(0.5f, new Color(1, 1, 1, 1));
            return tex["s"] = new GradientTexture2D { Gradient = g, FillFrom = new Vector2(0, 0), FillTo = new Vector2(1, 0), Width = 16, Height = 4 };
        }
        static Texture2D Dot()
        {
            if (tex.TryGetValue("d", out var t)) return t;
            var g = new Gradient(); g.SetColor(0, new Color(1, 1, 1, 1)); g.SetColor(1, new Color(1, 1, 1, 0));
            return tex["d"] = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Width = 32, Height = 32 };
        }

        void BuildRain()
        {
            // partículas na CPU: as da placa de vídeo usam uma caixa de visibilidade fixa e, ao girar ou afastar a
            // câmera, as gotas que já tinham caído saíam dela e o Godot parava de desenhar a chuva inteira
            rain = new CpuParticles3D
            {
                Amount = 1800, Lifetime = 1.1f, Preprocess = 1.1f, Emitting = false, LocalCoords = false,
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(20, 1, 20),
                Direction = new Vector3(0.12f, -1, 0.05f), Spread = 3, InitialVelocityMin = 17, InitialVelocityMax = 21, Gravity = new Vector3(0, -6, 0),
                Mesh = new QuadMesh
                {
                    Size = new Vector2(0.022f, 0.6f),
                    Material = rainMat = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                        AlbedoTexture = Streak(), AlbedoColor = new Color(0.75f, 0.82f, 0.95f, 0.38f), DisableFog = true,
                    },
                },
                ExtraCullMargin = 500,
            };
            AddChild(rain);
        }

        void BuildAsh()
        {
            ash = new GpuParticles3D
            {
                Amount = 600, Lifetime = 7f, Preprocess = 7f, Emitting = true, LocalCoords = false,
                VisibilityAabb = new Aabb(new Vector3(-40, -60, -40), new Vector3(80, 80, 80)), ExtraCullMargin = 200,
                ProcessMaterial = new ParticleProcessMaterial
                {
                    EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(20, 4, 20),
                    Direction = new Vector3(0.2f, -1, 0.1f), Spread = 35, InitialVelocityMin = 0.6f, InitialVelocityMax = 1.6f, Gravity = new Vector3(0.15f, -0.25f, 0),
                    TurbulenceEnabled = true, TurbulenceNoiseStrength = 0.6f, TurbulenceNoiseScale = 4f, ScaleMin = 0.4f, ScaleMax = 1.2f,
                    ColorRamp = new GradientTexture1D { Gradient = AshRamp() },
                },
                DrawPass1 = new QuadMesh
                {
                    Size = new Vector2(0.13f, 0.13f),
                    Material = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                        AlbedoTexture = Dot(), VertexColorUseAsAlbedo = true, DisableFog = true,
                    },
                },
            };
            AddChild(ash);
        }

        static Gradient AshRamp()
        {
            var g = new Gradient();
            g.SetColor(0, new Color(1f, 0.55f, 0.15f, 0f));
            g.SetColor(1, new Color(0.35f, 0.3f, 0.3f, 0f));
            g.AddPoint(0.1f, new Color(1f, 0.5f, 0.12f, 0.9f));
            g.AddPoint(0.6f, new Color(0.8f, 0.25f, 0.08f, 0.6f));
            return g;
        }

        /// <summary>Chove neste bloco de 7 min? (~22% do tempo; o mesmo para todos no mapa.)</summary>
        bool RainNow()
        {
            if (Force.HasValue) return Force.Value;
            long b = (long)(Time.GetUnixTimeFromSystem() / Block);
            uint h = (uint)(b * 2654435761L) ^ (uint)(W.Sim.Map.Id * 40503);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return h % 100 < 22;
        }

        /// <summary>Testes: aplica o tempo já (sem a transição de 12 s).</summary>
        public string Debug() => rain == null ? "sem chuva" : $"emit={rain.Emitting} vis={rain.IsVisibleInTree()} pos={rain.GlobalPosition} amount={amount}";

        public void ApplyNow() { Decide(); amount = want; checkT = 5; }

        void Decide()
        {
            if (cursed) { want = 1; return; }
            want = !indoor && RainNow() ? 1 : 0;
            Now = want > 0 ? Kind.Rain : Kind.Clear;
        }

        public override void _Process(double delta)
        {
            if (W == null) return;
            float dt = (float)delta;
            checkT -= dt;
            if (checkT <= 0) { checkT = 5; Decide(); }
            amount = Mathf.MoveToward(amount, want, dt / 12f);     // a chuva chega e vai embora em ~12 s
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                var c = cam.GlobalPosition;
                if (rain != null) { rain.GlobalPosition = new Vector3(c.X, c.Y + 9, c.Z); rain.Emitting = amount > 0.02f; rainMat.AlbedoColor = new Color(0.75f, 0.82f, 0.95f, 0.38f * amount); }
                if (ash != null) ash.GlobalPosition = new Vector3(c.X, c.Y + 6, c.Z);
            }
            // som da chuva acompanha a intensidade
            if (rainSfx.Stream != null && !cursed)
            {
                if (amount > 0.02f && !rainSfx.Playing) rainSfx.Play();
                rainSfx.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.0001f, amount * 0.3f));
                if (amount <= 0.02f && rainSfx.Playing) rainSfx.Stop();
            }
            // luz: chuva escurece e acinzenta; o clima amaldiçoado puxa para o vermelho
            float k = cursed ? 0.85f : amount;
            flash = Mathf.MoveToward(flash, 0, dt * 5f);
            W.WeatherFogK = cursed ? (indoor ? 0.3f : 0.42f) : 0.5f * amount;
            W.WeatherDim = (cursed ? 0.82f : Mathf.Lerp(1f, 0.72f, k)) + flash * 0.55f;
            // trovões
            if ((amount > 0.6f || cursed) && !indoor)
            {
                thunderT -= dt;
                if (thunderT <= 0) { thunderT = rng.RandfRange(cursed ? 10 : 9, cursed ? 30 : 26); Thunder(); }
            }
        }

        /// <summary>Um trovão: clarão fraco (duas piscadas), um raio fino longe e o ronco 1–3 s depois.</summary>
        public void Thunder()
        {
            var p = W.Sim?.Player;
            if (p == null) return;
            float ang = rng.RandfRange(0, Mathf.Tau), dist = rng.RandfRange(25, 60);
            var at = new Vector3(p.X + Mathf.Cos(ang) * dist, p.Y, p.Z + Mathf.Sin(ang) * dist);
            var tw = CreateTween();
            tw.TweenCallback(Callable.From(() => flash = 0.5f));
            tw.TweenInterval(0.12f);
            tw.TweenCallback(Callable.From(() => flash = 0.8f));
            if (!indoor) Bolt(at);
            tw.TweenInterval(dist / 30f + rng.RandfRange(0.4f, 1.2f));
            tw.TweenCallback(Callable.From(() =>
            {
                var s = Wav($"thunder{rng.RandiRange(1, 3)}");
                if (s == null) return;
                var a = new AudioStreamPlayer { Stream = s, Bus = "Fx", VolumeDb = Mathf.LinearToDb(Mathf.Max(0.0001f, 0.7f * (1.2f - dist / 75f))), PitchScale = rng.RandfRange(0.85f, 1.05f) };
                AddChild(a);
                a.Finished += a.QueueFree;
                a.Play();
            }));
        }

        /// <summary>Raio: uma linha quebrada do céu até o chão, fina, que some em 0,25 s.</summary>
        void Bolt(Vector3 ground)
        {
            var im = new ImmediateMesh();
            var mat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true,
                AlbedoColor = cursed ? new Color(1f, 0.35f, 0.25f, 0.9f) : new Color(0.85f, 0.9f, 1f, 0.85f),
            };
            var cam = GetViewport()?.GetCamera3D();
            var side = cam != null ? cam.GlobalTransform.Basis.X : Vector3.Right;
            im.SurfaceBegin(Mesh.PrimitiveType.Triangles, mat);
            var top = ground + Vector3.Up * 45;
            var pts = new System.Collections.Generic.List<Vector3> { top };
            int n = 9;
            for (int i = 1; i < n; i++)
            {
                var q = top.Lerp(ground, i / (float)n);
                pts.Add(q + side * rng.RandfRange(-2.2f, 2.2f) + Vector3.Forward * rng.RandfRange(-1f, 1f));
            }
            pts.Add(ground);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                float w0 = 0.35f * (1 - i / (float)pts.Count) + 0.08f, w1 = 0.35f * (1 - (i + 1) / (float)pts.Count) + 0.08f;
                Vector3 a0 = pts[i] - side * w0, a1 = pts[i] + side * w0, b0 = pts[i + 1] - side * w1, b1 = pts[i + 1] + side * w1;
                im.SurfaceAddVertex(a0); im.SurfaceAddVertex(a1); im.SurfaceAddVertex(b1);
                im.SurfaceAddVertex(a0); im.SurfaceAddVertex(b1); im.SurfaceAddVertex(b0);
            }
            im.SurfaceEnd();
            var mi = new MeshInstance3D { Mesh = im, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(mi);
            var tw = CreateTween();
            tw.TweenInterval(0.08f);
            tw.TweenProperty(mat, "albedo_color:a", 0f, 0.22f);
            tw.TweenCallback(Callable.From(mi.QueueFree));
        }
    }
}
