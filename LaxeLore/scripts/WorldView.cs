using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.World;

namespace LaxeLore
{
    /// <summary>
    /// Cena do mundo: carrega o mapa original, cria uma <see cref="Simulation"/> do núcleo e
    /// desenha o que ela diz (personagem, monstros, NPCs, itens, efeitos). Entrada do mouse e
    /// teclado vira comando para a simulação. Nada de regra de jogo aqui.
    /// </summary>
    public partial class WorldView : Node3D
    {
        const float PickRadiusPx = 55f;
        /// <summary>PROJETO: o clarão de golpe/crítico do original durava 1–1,7 s e ficava muito tempo na tela.</summary>
        const float HitFxSpeed = 2.4f;
        const string FxClick = "42108110", FxSelect = "42108140", FxHit = "42103202", FxCritSword = "42101312", FxCritBare = "42101212";

        public GameDb Db;
        public Simulation Sim;
        public TerrainGrid Grid;
        public MapLamps Lamps;
        public Hud Hud;
        public CameraRig Rig;
        public SkyDome sky;
        DirectionalLight3D sun;
        public Weather Weather;
        ulong tabDown;
        /// <summary>Testes: mostra os nomes do chão como se Tab estivesse segurado.</summary>
        public bool ShowGroundNames;
        WorldEnvironment env;
        readonly Dictionary<int, Node3D> views = new Dictionary<int, Node3D>();
        CharacterView playerView;
        Node3D selectFx;
        Entity selected;
        int phase;
        float saveT;
        bool traveling;

        public override void _Ready()
        {
            var game = Game.I;
            Db = game.Db;
            var c = game.Current;
            if (!Db.Maps.TryGetValue(c.MapId, out var map)) { map = Db.Maps.Values.First(); c.MapId = map.Id; }
            Grid = TerrainGrid.Load(game.Files.ReadBytes($"assets/maps/{map.Folder}.grid"));
            BuildEnvironment();
            var mapNode = ModelKit.Instance($"res://assets/maps/{map.Folder}.glb");
            AddChild(mapNode);
            ModelKit.FixMaterials(mapNode);
            ModelKit.FixTerrainLayers(mapNode);
            CollectMapMaterials(mapNode);
            LiveGrass(mapNode);
            Lamps = MapLamps.Build(this, mapNode, Db);   // postes e lanternas acendem à noite (PROJETO)
            sky = new SkyDome();
            AddChild(sky);
            sky.LoadSkies(J.Strs(map.Env, "skies"));

            // jogo online: conecta (ou continua conectado depois de uma viagem) antes de criar o mundo
            string netWhy = game.ServerAddress != "" ? game.ConnectOnline() : "";
            bool online = game.ServerAddress != "" && netWhy == "";
            Sim = new Simulation(Db, map, Grid, 0, online ? SimRole.Client : SimRole.Local) { Storage = game.Storage };
            Sfx.I?.MapMusic(map.Id);
            Rig = new CameraRig();
            AddChild(Rig);
            Hud = new Hud();
            Hud.Setup(this);
            AddChild(Hud);
            Sim.AddPlayer(c);
            Weather = new Weather();
            AddChild(Weather);
            Weather.Setup(this);
            if (online) game.Net.Attach(Sim, game.Net.Sim != null);
            DrainEvents();
            Rig.Target = playerView;
            ApplyLightMode();
            Hud.RefreshInventory();
            Hud.RefreshQuests();
            RefreshQuestMarks();
            Hud.Log($"{map.Name}. Bem-vindo, {c.Name}!");
            Hud.ShowArea(map.Name);
            if (c.Level == 1 && c.Exp == 0) Hud.Log("Dica: fale com os NPCs (clique neles). O mestre de skills da sua classe ensina habilidades.");
            if (online) Hud.Log($"Online em {game.ServerAddress}: {game.Net.Online} jogador(es). Clique em outro jogador para grupo, troca ou duelo; P abre a comunidade.");
            else if (game.ServerAddress != "") Hud.Log($"Não conectou ao servidor ({netWhy}). Jogando sozinho.");
            game.HideLoading();
        }

        // ================================================================ ambiente (luz e névoa do .cfg)
        void BuildEnvironment()
        {
            sun = new DirectionalLight3D
            {
                RotationDegrees = new Vector3(-55, 35, 0), DirectionalShadowMaxDistance = 45, ShadowBlur = 1.5f,
                ShadowOpacity = 0.6f, ShadowBias = 0.05f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            };
            AddChild(sun);
            env = new WorldEnvironment
            {
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color, AmbientLightSource = Godot.Environment.AmbientSource.Color,
                    TonemapMode = Godot.Environment.ToneMapper.Linear, FogEnabled = true, FogSkyAffect = 0,
                },
            };
            AddChild(env);
        }

        // ---------------------------------------------------------------- iluminação
        // O mapa original é "lightmapped": a luz e as sombras já estão gravadas nas cores de
        // vértice. Por isso o modo padrão desenha o mapa sem luz em tempo real (como o
        // Gamebryo) e põe uma sombra redonda sob personagens e monstros, como no Priston Tale.
        // O modo dinâmico (opções, tecla O) liga luz e sombras em tempo real em tudo.
        readonly List<StandardMaterial3D> mapMats = new List<StandardMaterial3D>();
        readonly List<GeometryInstance3D> mapGeoms = new List<GeometryInstance3D>();
        public IReadOnlyList<GeometryInstance3D> MapGeoms => mapGeoms;
        readonly Dictionary<int, Decal> blobs = new Dictionary<int, Decal>();

        void CollectMapMaterials(Node mapNode)
        {
            var seen = new HashSet<StandardMaterial3D>();
            foreach (var n in mapNode.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                mapGeoms.Add(mi);
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                    if (mi.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D m && seen.Add(m)) mapMats.Add(m);
            }
        }

        // ---------------------------------------------------------------- grama viva (PROJETO)
        readonly List<ShaderMaterial> grassMats = new List<ShaderMaterial>();
        // grama e plantas baixas que balançam (os nomes das texturas do original): capim, juncos d'água (shuicao),
        // samambaias (valplant), folhas e flores de chão (wsjcao, flower_cro, hehua), trepadeiras (mo-v, t_stem)
        static readonly string[] GrassTex = { "grass", "fieldgrass", "_pul", "pul_", "pool", "cao0", "shuicao", "valplant", "flower_cro", "hehua", "_mo-v-", "t_stem", "min_treel", "l-p-01", "zan0" };

        /// <summary>Troca o material dos tufos de grama pelo shaders/grass.gdshader (vento e o jogador abrindo a grama).</summary>
        void LiveGrass(Node mapNode)
        {
            if (!RenderingServer.GlobalShaderParameterGetList().Contains("lx_player"))
            {
                RenderingServer.GlobalShaderParameterAdd("lx_player", RenderingServer.GlobalShaderParameterType.Vec3, Vector3.Zero);
                RenderingServer.GlobalShaderParameterAdd("lx_wind", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(1, 0.3f, 0.06f, 0));
            }
            var shader = GD.Load<Shader>("res://shaders/grass.gdshader");
            var made = new Dictionary<StandardMaterial3D, ShaderMaterial>();
            foreach (var n in mapNode.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mi = (MeshInstance3D)n;
                if (mi.Mesh == null) continue;
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                {
                    if (mi.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D m || m.AlbedoTexture == null) continue;
                    if (m.Transparency != BaseMaterial3D.TransparencyEnum.AlphaScissor && m.Transparency != BaseMaterial3D.TransparencyEnum.AlphaHash && m.Transparency != BaseMaterial3D.TransparencyEnum.Alpha && m.Transparency != BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass) continue;
                    string tn = (m.AlbedoTexture.ResourcePath + " " + m.AlbedoTexture.ResourceName).ToLowerInvariant();
                    if (!GrassTex.Any(tn.Contains)) continue;
                    if (IsGroundLayer(mi.Mesh, i)) continue;   // camada de grama pintada no chão: fica como no mapa
                    if (!made.TryGetValue(m, out var g))
                    {
                        g = new ShaderMaterial { Shader = shader };
                        g.SetShaderParameter("albedo_tex", m.AlbedoTexture);
                        g.SetShaderParameter("use_vcolor", m.VertexColorUseAsAlbedo);
                        g.SetShaderParameter("alpha_cut", m.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor ? m.AlphaScissorThreshold : 0.5f);
                        made[m] = g;
                        grassMats.Add(g);
                    }
                    mi.SetSurfaceOverrideMaterial(i, g);
                }
            }
        }

        /// <summary>A superfície é chão (camada deitada, normais para cima, textura repetida) e não tufo em pé?
        /// O balanço é só para tufos: no chão ele entortava e borrava a textura.</summary>
        static bool IsGroundLayer(Mesh mesh, int surf)
        {
            // camada de chão = deitada (quase sem altura perto da largura) ou com a textura repetida; tufo em pé (mesmo
            // com as normais viradas para cima, como muitos tufos do original) continua balançando
            try
            {
                var arr = mesh.SurfaceGetArrays(surf);
                var uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var vtx = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (vtx.Length == 0) return true;
                var bb = new Aabb(vtx[0], Vector3.Zero);
                foreach (var v in vtx) bb = bb.Expand(v);
                float flat = Mathf.Max(bb.Size.X, bb.Size.Z);
                float minV = float.MaxValue, maxV = float.MinValue;
                foreach (var t in uv) { minV = Mathf.Min(minV, t.Y); maxV = Mathf.Max(maxV, t.Y); }
                bool lying = flat > 1.5f && bb.Size.Y < flat * 0.08f;
                bool tiled = uv.Length > 0 && (maxV - minV) > 1.6f;
                return lying || tiled;
            }
            catch { return false; }
        }

        /// <summary>Vento e posição do jogador para a grama (todo quadro).</summary>
        void UpdateGrass()
        {
            if (grassMats.Count == 0 || Sim?.Player == null) return;
            var p = Sim.Player;
            RenderingServer.GlobalShaderParameterSet("lx_player", new Vector3(p.X, p.Y, p.Z));
            float baseWind = Weather != null && Weather.Now == Weather.Kind.Rain ? 0.16f : Weather != null && Weather.Now == Weather.Kind.Cursed ? 0.11f : 0.07f;
            float ang = 0.6f + 0.5f * Mathf.Sin((float)(Time.GetTicksMsec() / 1000.0) * 0.013f);
            RenderingServer.GlobalShaderParameterSet("lx_wind", new Vector4(Mathf.Cos(ang), Mathf.Sin(ang), baseWind, 0));
        }

        public bool Dynamic => false;   // modo dinâmico desligado: o mapa original já tem luz e sombra gravadas (lightmap)
        /// <summary>Ajuste fino do modo dinâmico (testes).</summary>
        public float DynSun = 0.5f, DynAmbient = 1.0f;

        public void ApplyLightMode()
        {
            bool dyn = Dynamic;
            foreach (var g in mapGeoms) g.CastShadow = dyn ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            foreach (var m in mapMats)
            {
                m.ShadingMode = dyn ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded;
                if (m.EmissionTexture != null) m.EmissionEnabled = !dyn ? true : false;   // no modo dinâmico o brilho da folhagem estourava (laranja)
            }
            sun.ShadowEnabled = dyn;
            foreach (var b in blobs.Values) if (IsInstanceValid(b)) b.Visible = !dyn;
            UpdateDayLight(true);
        }

        static Color Col(object o, string p, double d = 0) => new Color((float)J.Num(o, p + "R", d), (float)J.Num(o, p + "G", d), (float)J.Num(o, p + "B", d));

        // ---------------------------------------------------------------- dia e noite (PROJETO)
        /// <summary>Luz de um momento do dia: tom do mapa, sol, ambiente e névoa.</summary>
        struct LightState
        {
            public Color Tint, Sun, Amb, Fog;
            public float SunE, AmbE, FogD;
            public static LightState Lerp(LightState a, LightState b, float t) => new LightState
            {
                Tint = a.Tint.Lerp(b.Tint, t), Sun = a.Sun.Lerp(b.Sun, t), Amb = a.Amb.Lerp(b.Amb, t), Fog = a.Fog.Lerp(b.Fog, t),
                SunE = Mathf.Lerp(a.SunE, b.SunE, t), AmbE = Mathf.Lerp(a.AmbE, b.AmbE, t), FogD = Mathf.Lerp(a.FogD, b.FogD, t),
            };
        }

        /// <summary>Segundos reais de um dia do jogo (48 min). A hora sai do relógio do sistema: igual para todos.</summary>
        public const double DayLength = 2880;
        /// <summary>Horas somadas pela tecla T / testes.</summary>
        public double HourOffset;
        /// <summary>Hora do jogo (0..24).</summary>
        public float Hour => (float)((((Time.GetUnixTimeFromSystem() % DayLength) / DayLength * 24 + HourOffset) % 24 + 24) % 24);
        LightState[] keys;
        float lightT = 99;

        static Color Gray(Color c) { float l = c.R * 0.3f + c.G * 0.59f + c.B * 0.11f; return new Color(l, l, l); }

        /// <summary>Luz de um dos 3 períodos do .cfg (meio-dia, entardecer, noite), com os ajustes do projeto.</summary>
        LightState Period(int p)
        {
            string key = new[] { "NOON", "DUSK", "NIGHT" }[p];
            var L = J.Obj(Sim.Map.Env, "TERRAIN_LIGHT_" + key);
            var noon = J.Obj(Sim.Map.Env, "TERRAIN_LIGHT_NOON");
            float dim = (float)J.Num(L, "DirDimmer", 1);
            var dif = Col(L, "DirDiffuse", 1);
            // tom do período em relação ao meio-dia (o lightmap já é a luz do meio-dia)
            Color total = Col(L, "DirAmbient", 0.3) + dif * dim, totalNoon = Col(noon, "DirAmbient", 0.3) + Col(noon, "DirDiffuse", 1) * (float)J.Num(noon, "DirDimmer", 1);
            var tint = new Color(Mathf.Clamp(total.R / Mathf.Max(totalNoon.R, 0.01f), 0.2f, 1.1f),
                                 Mathf.Clamp(total.G / Mathf.Max(totalNoon.G, 0.01f), 0.2f, 1.1f),
                                 Mathf.Clamp(total.B / Mathf.Max(totalNoon.B, 0.01f), 0.2f, 1.1f));
            var st = new LightState();
            // PROJETO: o meio-dia do original estourava (o lightmap já vem claro): 88%; o entardecer era laranja
            // demais: metade da cor vira cinza e fica um pouco mais escuro; a noite fica como era
            if (p == 0) tint = new Color(0.88f, 0.88f, 0.9f);
            else if (p == 1) { tint = Gray(tint).Lerp(tint, 0.4f) * 0.92f; tint = new Color(Mathf.Min(tint.R, 1), Mathf.Min(tint.G, 1), Mathf.Min(tint.B, 1)); }
            st.Tint = tint;
            var CL = J.Obj(Sim.Map.Env, "CHARACTER_LIGHT_" + key);
            if (CL != null)
            {
                // personagens e monstros: a luz própria deles no .cfg (CHARACTER_LIGHT_*), não a do terreno
                var pd = Col(CL, "PointDiffuse", 0.6);
                float pm = Mathf.Max(0.01f, Mathf.Max(pd.R, Mathf.Max(pd.G, pd.B)));
                st.Sun = new Color(pd.R / pm, pd.G / pm, pd.B / pm);
                st.SunE = Mathf.Clamp(pm * (float)J.Num(CL, "PointDimmer", 0.7) * 1.3f, 0.15f, 1.0f);
                var ca = Col(CL, "Ambient", 0.3) + Col(CL, "PointAmbient", 0.4);
                st.Amb = new Color(Mathf.Max(ca.R, 0.25f), Mathf.Max(ca.G, 0.25f), Mathf.Max(ca.B, 0.25f));
                st.AmbE = 1.25f;
            }
            else
            {
                st.Sun = Colors.White;
                st.SunE = Mathf.Clamp(dim * 0.55f, 0.1f, 1.1f);
                st.Amb = new Color(0.55f, 0.55f, 0.6f) * tint;
                st.AmbE = 1.6f;
            }
            if (p == 0) st.SunE *= 0.9f;
            if (p == 1) st.Sun = Gray(st.Sun).Lerp(st.Sun, 0.5f);
            var fog = J.Obj(Sim.Map.Env, "FOG");
            string pre = new[] { "Noon", "Dusk", "Night" }[p];
            st.Fog = Col(fog, pre + "Color", 0.6);
            st.FogD = 0.03f * (float)J.Num(fog, pre + "Depth", 0.15);
            // PROJETO: a névoa do entardecer do original é vermelho-alaranjada e 4–5× mais densa que a do dia (era ela
            // que deixava tudo laranja): fica um lilás acinzentado com só um toque da cor original, na densidade do dia
            if (p == 1) { st.Fog = new Color(0.44f, 0.38f, 0.44f).Lerp(st.Fog, 0.22f); st.FogD = Mathf.Min(st.FogD, 0.03f * 0.28f); }
            if (p == 0) st.FogD *= 0.8f;
            st.FogD *= 0.72f;   // PROJETO: névoa um pouco mais leve em todos os períodos
            return st;
        }

        /// <summary>
        /// Pesos dos 3 céus/luzes por hora: noite até 5h, amanhecer (meio entardecer) às 6h30, dia das 8h às 16h,
        /// entardecer às 18h, noite a partir das 19h30.
        /// </summary>
        static (int a, int b, float t) Blend(float h)
        {
            if (h < 5f) return (2, 2, 0);
            if (h < 6.5f) return (2, 1, Mathf.SmoothStep(0, 1, (h - 5f) / 1.5f) * 0.6f);
            if (h < 8f) return (1, 0, 0.4f + 0.6f * Mathf.SmoothStep(0, 1, (h - 6.5f) / 1.5f));
            if (h < 16f) return (0, 0, 0);
            if (h < 18f) return (0, 1, Mathf.SmoothStep(0, 1, (h - 16f) / 2f));
            if (h < 19.5f) return (1, 2, Mathf.SmoothStep(0, 1, (h - 18f) / 1.5f));
            return (2, 2, 0);
        }

        /// <summary>Período dominante agora (0 dia, 1 entardecer, 2 noite).</summary>
        public int PeriodNow { get { var (a, b, t) = Blend(Hour); return t < 0.5f ? a : b; } }

        /// <summary>Teclado T / testes: pula para o meio de um período (12h, 17h30, 23h).</summary>
        public void ApplyPeriod(int p)
        {
            float want = new[] { 12f, 17.6f, 23f }[Mathf.Clamp(p, 0, 2)];
            HourOffset = 0;
            HourOffset = want - Hour;
            phase = p;
            UpdateDayLight(true);
        }

        /// <summary>Hora fixa (testes).</summary>
        public void SetHour(float h) { HourOffset = 0; HourOffset = h - Hour; UpdateDayLight(true); }

        void UpdateDayLight(bool now = false)
        {
            if (keys == null || now) keys = new[] { Period(0), Period(1), Period(2) };
            var (a, b, t) = Blend(Hour);
            var st = LightState.Lerp(keys[a], keys[b], t);
            ApplyLight(st);
            sky.SetBlend(a, b, t);
            phase = t < 0.5f ? a : b;
        }

        void ApplyLight(LightState st)
        {
            var w = WeatherDim;
            foreach (var m in mapMats) m.AlbedoColor = Dynamic ? Colors.White : new Color(st.Tint.R * w, st.Tint.G * w, st.Tint.B * w, m.AlbedoColor.A);
            foreach (var g in grassMats) g.SetShaderParameter("tint", new Color(st.Tint.R * w, st.Tint.G * w, st.Tint.B * w, 1));
            sun.LightColor = st.Sun;
            sun.LightEnergy = st.SunE * w;
            var e = env.Environment;
            e.AmbientLightColor = st.Amb;
            e.AmbientLightEnergy = st.AmbE * Mathf.Lerp(1, w, 0.6f);
            // chuva: a névoa do momento fica cinza-azulada (na mesma claridade, para a noite continuar escura);
            // clima amaldiçoado: puxa para a cor dele
            var wf = WeatherCursed ? WeatherFog : Gray(st.Fog) * new Color(0.95f, 1f, 1.08f);
            var fog = st.Fog.Lerp(wf, WeatherFogK);
            e.FogLightColor = fog;
            e.FogDensity = st.FogD * (1 + WeatherFogK * (st.FogD > 0.015f ? 0.6f : 1.5f));
            e.BackgroundColor = fog;
            GraphicsSettings.I.ApplyEnv(e, Mathf.Lerp(1f, 0.8f, WeatherFogK));
        }

        /// <summary>Tempo (chuva/clima especial): escurece e puxa a névoa para outra cor (PROJETO, Weather.cs).</summary>
        public float WeatherDim = 1f, WeatherFogK;
        public bool WeatherCursed;
        public Color WeatherFog = new Color(0.5f, 0.55f, 0.6f);

        /// <summary>
        /// Sombra redonda sob um ator (como no Priston Tale). É um Decal: projeta no terreno
        /// renderizado de verdade (que difere alguns cm da grade). Personagens e monstros ficam
        /// na camada 2, que o decal ignora, para a sombra não pintar os pés.
        /// </summary>
        static Texture2D blobTex;

        void AddBlob(int id, Node3D view, float radius)
        {
            if (blobTex == null)
            {
                const int N = 64;
                var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp(1f - Mathf.SmoothStep(0.3f, 1f, dist), 0, 1) * 0.72f;
                        img.SetPixel(x, y, new Color(0, 0, 0, a));
                    }
                blobTex = ImageTexture.CreateFromImage(img);
            }
            ActorLayer(view);
            var d = new Decal
            {
                TextureAlbedo = blobTex, Size = new Vector3(radius * 2, 3f, radius * 2), CullMask = 1,
                UpperFade = 0.3f, LowerFade = 0.3f, Visible = !Dynamic, NormalFade = 0.4f,
            };
            view.AddChild(d);
            d.Position = new Vector3(0, 0.5f, 0);
            blobs[id] = d;
        }

        static void ActorLayer(Node view)
        {
            foreach (var n in view.FindChildren("*", "VisualInstance3D", true, false))
                if (!(n is Decal)) ((VisualInstance3D)n).Layers = 2;
        }

        void UpdateBlob(int id, Entity e)
        {
            if (!blobs.TryGetValue(id, out var b) || !IsInstanceValid(b)) return;
            b.Visible = !Dynamic && e.Visible && !(e.Dead && e is MonsterEntity);
        }

        // ================================================================ loop
        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.1f);
            ReadMovementKeys();
            // modo GM: CTRL segurado corre 4× mais rápido (não vale com o chat aberto)
            if (Sim.Player != null) Sim.Player.GmBoost = Sim.Player.C.GmOn && Input.IsKeyPressed(Key.Ctrl) && !Hud.ChatFocused;
            if (Sim.NetRole == SimRole.Client) Game.I.Net?.Update(dt);
            Sim.Tick(dt);
            DrainEvents();
            CullMonsters(dt);
            ItemView.ShowAll = ShowGroundNames || (tabDown > 0 && Time.GetTicksMsec() - tabDown >= 150 && Input.IsKeyPressed(Key.Tab));
            UpdateGrass();
            lightT += dt;
            if (lightT > 0.5f) { lightT = 0; UpdateDayLight(); }
            SoundSteps(dt);
            foreach (var kv in views)
            {
                if (!Sim.Entities.TryGetValue(kv.Key, out var e)) continue;
                var v = kv.Value;
                var target = new Vector3(e.X, e.Y, e.Z);
                v.GlobalPosition = v.GlobalPosition.DistanceTo(target) > 3 ? target : v.GlobalPosition.Lerp(target, Mathf.Min(1, dt * 20));
                v.Rotation = new Vector3(0, e.Facing, 0);
                v.Visible = e.Visible && !(talking && e is PlayerEntity);
                UpdateBlob(kv.Key, e);
                if (v is CharacterView cv)
                {
                    cv.Sync(e.Anim, e.AnimSpeed, e.AnimLoop, e.AnimSerial);
                    if (cv == playerView) SyncDisguise(cv, (PlayerEntity)e);
                    if (cv.Jump != null)
                    {
                        cv.Jump.Progress = e is PlayerEntity jp && jp.Jumping ? 1 - jp.JumpT / Simulation.JumpTime : -1;
                        cv.Jump.Moving = e is PlayerEntity jm && (jm.JumpVX != 0 || jm.JumpVZ != 0);
                    }
                }
                else if (v is ActorView av) av.Sync(e.Anim, e.AnimSpeed, e.AnimLoop, e.AnimSerial);
            }
            if (selected != null)
            {
                if (!Sim.Entities.ContainsKey(selected.Id) || selected.Dead) Select(null);
                else if (selected is MonsterEntity m) Hud.ShowTarget(m.Def.Name, m.Hp, m.Sheet.MaxHp, m.Def.Level);
            }
            if (Hud.OpenNpc != null && Sim.Player.Dist(Hud.OpenNpc) > 6) Hud.CloseNpcWindows();
            saveT += dt;
            if (saveT > 10) { saveT = 0; Save(); }
        }

        public void Save()
        {
            if (traveling) return;
            Sim.SaveState();
            Game.I.Save();
        }

        void DrainEvents()
        {
            if (Sim.Events.Count == 0) return;
            var evs = Sim.Events.ToList();
            Sim.Events.Clear();
            bool inv = false, questsDirty = false;
            foreach (var ev in evs)
            {
                switch (ev.Type)
                {
                    case EvType.Spawned: CreateView(ev.Entity); break;
                    case EvType.Removed:
                        if (views.TryGetValue(ev.Entity, out var rv)) { rv.QueueFree(); views.Remove(ev.Entity); blobs.Remove(ev.Entity); }
                        farMonsters.Remove(ev.Entity);
                        if (selected?.Id == ev.Entity) Select(null);
                        break;
                    case EvType.Message: Hud?.Log(ev.Text); break;
                    case EvType.Hit: ShowHit(ev); break;
                    case EvType.Throw: if (ev.Text == "bow" || ev.Text == "crossbow") ThrowArrow(ev); else ThrowSpectre(ev); break;
                    case EvType.Effect: FxAt(ev.Entity, ev.Fx, 0.05f, true, true); break;
                    case EvType.SkillCast:
                        if (Db.Skills.TryGetValue(ev.Value, out var cs) && Simulation.AreaAtTarget(cs) && ViewOf(ev.Target) is Node3D tv && ViewOf(ev.Entity) is Node3D cv)
                        {
                            // Arrow Shower: a chuva de flechas cai no chão ao redor do alvo, virada do usuário para o alvo
                            var d = tv.GlobalPosition - cv.GlobalPosition;
                            Fx.Spawn(this, ev.Fx, tv.GlobalPosition + Vector3.Up * 0.05f, null, 1f, false, Mathf.Atan2(d.X, d.Z));
                        }
                        else FxAt(ev.Entity, ev.Fx, 0.05f, true, true);
                        SoundSkill(ev);
                        break;
                    case EvType.BuffStart: FxAt(ev.Entity, ev.Fx, 0.05f, true, true); break;
                    case EvType.LevelUp: FxAt(ev.Entity, ev.Fx, 0.03f, true); if (ev.Entity == Sim.Player?.Id) Sfx.I?.Ui("levelup", 1f); break;
                    case EvType.ItemPicked: if (ev.Entity == Sim.Player?.Id) Sfx.I?.Ui("pickup"); break;
                    case EvType.Inventory: inv = true; break;
                    case EvType.Quest: questsDirty = true; break;
                    case EvType.Collect: Hud.CollectEvent(ev); break;
                    case EvType.Durability: Hud.RefreshWear(); break;
                    case EvType.Gauge: Hud.RefreshGauge(); break;
                    case EvType.Warehouse: Game.I.Save(); break;   // guarda na hora: item nunca some se o jogo fechar
                    case EvType.Stats when Sim.Entities.TryGetValue(ev.Entity, out var se) && se is PlayerEntity sp && sp.Remote:
                        if (ViewOf(sp.Id) is CharacterView rcv) { rcv.Build(Db, sp.C); if (rcv.GetNodeOrNull<Label3D>("Tag") is Label3D tg) tg.Text = RemoteTag(sp); }
                        break;
                    case EvType.Stats:
                        if (ev.Entity == Sim.Player?.Id && playerView != null)
                        {
                            playerView.Build(Db, Sim.Player.C);
                            ActorLayer(playerView);
                            inv = true;
                        }
                        break;
                    case EvType.NpcDialog:
                        if (Sim.Entities.TryGetValue(ev.Target, out var ne) && ne is NpcEntity npc) Hud.ShowNpc(npc);
                        break;
                    case EvType.Speech: Bubble(ev.Entity, Translate(ev.Text)); break;
                    case EvType.Travel: Sfx.I?.Ui("travel"); traveling = true; CallDeferred(nameof(DoTravel)); break;
                    case EvType.Died:
                        SoundDied(ev.Entity);
                        // monstros sem animação de morte no cliente (os esqueletos 1021x não têm o 82026451): tomba
                        if (Sim.Entities.TryGetValue(ev.Entity, out var de) && de is MonsterEntity dm && ViewOf(ev.Entity) is ActorView dv
                            && (dm.Def.Roles == null || !dm.Def.Roles.TryGetValue("die", out var dieA) || string.IsNullOrEmpty(dieA)))
                            dv.FallOver();
                        if (selected?.Id == ev.Entity) Select(null);
                        break;
                }
            }
            if (inv && Hud != null) { Hud.RefreshInventory(); Hud.RefreshWarp(); Hud.RefreshDisguise(); Hud.RefreshCombination(); }
            if ((questsDirty || inv) && Hud != null) { Hud.RefreshQuests(); RefreshQuestMarks(); }
        }

        /// <summary>
        /// Os mapas de 2008 têm até ~1000 monstros. O jogo original só desenhava os que estavam perto;
        /// aqui o monstro só ganha modelo a menos de ViewIn metros do jogador e o perde além de ViewOut.
        /// A simulação continua rodando todos.
        /// </summary>
        public const float ViewIn = 70f, ViewOut = 90f;
        readonly HashSet<int> farMonsters = new HashSet<int>();
        float cullT;

        void CullMonsters(float dt)
        {
            cullT += dt;
            if (cullT < 0.25f || Sim.Player == null) return;
            cullT = 0;
            var p = Sim.Player;
            foreach (var id in farMonsters.ToList())
                if (Sim.Entities.TryGetValue(id, out var e)) { if (e.Dist(p) < ViewIn) { farMonsters.Remove(id); CreateView(id); } }
                else farMonsters.Remove(id);
            foreach (var kv in views.ToList())
                if (Sim.Entities.TryGetValue(kv.Key, out var e) && e is MonsterEntity && e.Dist(p) > ViewOut && selected?.Id != kv.Key)
                {
                    kv.Value.QueueFree(); views.Remove(kv.Key); blobs.Remove(kv.Key); farMonsters.Add(kv.Key);
                }
        }

        void CreateView(int id)
        {
            var e = Sim.Entities[id];
            if (e is MonsterEntity && Sim.Player != null && e.Dist(Sim.Player) > ViewIn) { farMonsters.Add(id); return; }
            Node3D v;
            switch (e)
            {
                case PlayerEntity rp when rp.Remote:
                {
                    // outro jogador (online): o mesmo boneco, com nome (e clã) em cima
                    var ov = new CharacterView();
                    AddChild(ov);
                    ov.Build(Db, rp.C);
                    var tag = new Label3D
                    {
                        Text = RemoteTag(rp), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = OrigView.NameFont, FontSize = 34, PixelSize = 0.006f, OutlineSize = 8,
                        Position = new Vector3(0, 2.05f, 0), Modulate = new Color(0.75f, 0.9f, 1f), Name = "Tag",
                    };
                    ov.AddChild(tag);
                    v = ov;
                    break;
                }
                case PlayerEntity p:
                    playerView = new CharacterView();
                    AddChild(playerView);
                    playerView.Build(Db, p.C);
                    v = playerView;
                    break;
                case MonsterEntity m:
                {
                    var av = new ActorView();
                    AddChild(av);
                    av.GlobalPosition = new Vector3(e.X, e.Y, e.Z);
                    av.Load($"res://assets/monsters/{m.Def.Model}.glb", m.Def.Scale, m.Def.Ground);
                    if (m.Def.Tint != null) ModelKit.Tint(av.Model, m.Def.Tint, 0.25f);   // elite (PROJETO)
                    v = av;
                    break;
                }
                case NpcEntity n:
                {
                    var av = new ActorView();
                    AddChild(av);
                    av.GlobalPosition = new Vector3(e.X, e.Y, e.Z);
                    av.Load($"res://assets/npcs/{n.Def.Model}.glb", 1f, n.Def.Ground);
                    av.SnapFeet = true;
                    var name = new Label3D
                    {
                        Text = $"{n.Def.Name}\n<{n.Def.Title}>", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = OrigView.NameFont, FontSize = 34,
                        PixelSize = 0.006f, OutlineSize = 8, Position = new Vector3(0, av.Height + 0.35f, 0), NoDepthTest = false,
                        Modulate = new Color(0.75f, 1f, 0.75f),
                    };
                    av.AddChild(name);
                    var mark = new Label3D
                    {
                        Text = "", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 72, PixelSize = 0.006f, OutlineSize = 14,
                        Position = new Vector3(0, av.Height + 0.85f, 0), Modulate = new Color(1f, 0.85f, 0.2f), Visible = false,
                    };
                    av.AddChild(mark);
                    questMarks[id] = mark;
                    v = av;
                    break;
                }
                case CollectNode cn:
                {
                    var cv = new CollectView();
                    AddChild(cv);
                    cv.GlobalPosition = new Vector3(e.X, e.Y, e.Z);
                    cv.Setup(cn);
                    v = cv;
                    break;
                }
                case GroundItem g:
                {
                    var iv = new ItemView();
                    AddChild(iv);
                    iv.GlobalPosition = new Vector3(e.X, e.Y, e.Z);
                    iv.Setup(Db.Item(g.ItemId), g.ItemId, g.Count);
                    v = iv;
                    break;
                }
                default: return;
            }
            v.GlobalPosition = new Vector3(e.X, e.Y, e.Z);
            views[id] = v;
            if (!(e is GroundItem) && !(e is CollectNode))
                AddBlob(id, v, e is MonsterEntity mm ? Mathf.Clamp(mm.Radius * 1.1f, 0.45f, 2.5f) : 0.42f);
        }

        // ================================================================ transformação (2008)
        ActorView disguiseView;
        string disguiseId = "";
        string disguiseAnim = "";
        int disguiseSerial;

        /// <summary>Transformado: o boneco do personagem some e o modelo do monstro anda e bate no lugar dele.</summary>
        void SyncDisguise(CharacterView cv, PlayerEntity p)
        {
            var d = Sim.Disguise;
            string want = d?.Id ?? "";
            if (want != disguiseId)
            {
                disguiseId = want;
                if (disguiseView != null && IsInstanceValid(disguiseView)) disguiseView.QueueFree();
                disguiseView = null;
                if (d != null)
                {
                    disguiseView = new ActorView { Name = "Disguise" };
                    cv.AddChild(disguiseView);
                    disguiseView.Load($"res://assets/monsters/{d.Model}.glb", d.Scale, d.Ground);
                    disguiseAnim = "";
                }
                if (cv.Model != null) cv.Model.Visible = d == null;
                foreach (var g in cv.GetChildren().OfType<Node3D>()) if (g != cv.Model && g != disguiseView && g is not Label3D) g.Visible = d == null;
            }
            if (d == null || disguiseView == null) return;
            if (cv.Model != null && cv.Model.Visible) cv.Model.Visible = false;   // o boneco é refeito ao trocar de equipamento
            string role = p.Dead ? "die" : p.Action == "attack" || p.Action == "skill" ? "attack"
                        : (p.Action == "move" || p.DirectMoving || p.Path.Count > 0) ? (p.Running && d.Roles.ContainsKey("run") ? "run" : "walk") : "idle";
            if (!d.Roles.TryGetValue(role, out var anim) && !d.Roles.TryGetValue("idle", out anim)) return;
            bool restart = role == "attack" && p.AnimSerial != disguiseSerial;
            if (anim != disguiseAnim || restart)
            {
                disguiseAnim = anim; disguiseSerial = p.AnimSerial;
                disguiseView.Sync(anim, 1, role != "attack" && role != "die", disguiseView.GetHashCode() + p.AnimSerial + anim.GetHashCode());
            }
        }

        // ================================================================ marcas de quest nos NPCs
        readonly Dictionary<int, Label3D> questMarks = new Dictionary<int, Label3D>();

        /// <summary>! amarelo: tem quest nova · ? amarelo: quest pronta para entregar · ? cinza: quest em andamento que termina nele.</summary>
        /// <summary>Marca de quest de um NPC: "!" quest nova, "?" amarelo pronta para entregar, "?" cinza em andamento; "" nenhuma.</summary>
        public (string mark, Color col) QuestMark(NpcEntity n)
        {
            var list = Sim.QuestsAt(n.Def.Id);
            if (list.Any(x => x.st == Simulation.QuestState.Ready && x.q.End == n.Def.Id)) return ("?", new Color(1f, 0.85f, 0.2f));
            if (list.Any(x => x.st == Simulation.QuestState.Available)) return ("!", new Color(1f, 0.85f, 0.2f));
            if (list.Any(x => x.st == Simulation.QuestState.Active && x.q.End == n.Def.Id)) return ("?", new Color(0.75f, 0.75f, 0.75f));
            return ("", Colors.White);
        }

        public void RefreshQuestMarks()
        {
            foreach (var kv in questMarks.ToList())
            {
                if (!IsInstanceValid(kv.Value)) { questMarks.Remove(kv.Key); continue; }
                if (!Sim.Entities.TryGetValue(kv.Key, out var e) || !(e is NpcEntity n)) continue;
                var list = Sim.QuestsAt(n.Def.Id);
                string t = ""; var col = new Color(1f, 0.85f, 0.2f);
                if (list.Any(x => x.st == Simulation.QuestState.Ready && x.q.End == n.Def.Id)) t = "?";
                else if (list.Any(x => x.st == Simulation.QuestState.Available)) t = "!";
                else if (list.Any(x => x.st == Simulation.QuestState.Active && x.q.End == n.Def.Id)) { t = "?"; col = new Color(0.75f, 0.75f, 0.75f); }
                kv.Value.Text = t; kv.Value.Modulate = col; kv.Value.Visible = t != "";
            }
        }

        // ================================================================ efeitos e textos
        Node3D ViewOf(int id) => views.TryGetValue(id, out var v) ? v : null;
        public Node3D ViewOfPublic(int id) => ViewOf(id);

        void FxAt(int entity, string fx, float up, bool follow, bool turn = false)
        {
            var v = ViewOf(entity);
            if (v == null || string.IsNullOrEmpty(fx)) return;
            Fx.Spawn(this, fx, v.GlobalPosition + Vector3.Up * up, follow ? v : null, 1f, false, turn ? v.GlobalRotation.Y : float.NaN, turn);
        }

        float HeightOf(int id) => ViewOf(id) is ActorView av ? av.Height : 1.7f;
        public float HeightOfEntity(int id) => HeightOf(id);

        /// <summary>Altura de verdade do modelo desenhado (topo da caixa das malhas acima dos pés), para enquadrar a conversa.</summary>
        public float VisualHeight(int id)
        {
            if (ViewOf(id) is not Node3D v || !Sim.Entities.TryGetValue(id, out var e)) return HeightOf(id);
            // a caixa das malhas com pele não acompanha a pose: usa o osso da cabeça (Biped "Bip01 Head") + o crânio
            var sk = ModelKit.Skeleton(v);
            if (sk != null)
            {
                int b = sk.FindBone("Bip01 Head");
                if (b < 0) for (int i = 0; i < sk.GetBoneCount(); i++) if (sk.GetBoneName(i).Contains("Head")) { b = i; break; }
                if (b >= 0)
                {
                    float headY = (sk.GlobalTransform * sk.GetBoneGlobalPose(b)).Origin.Y;
                    float h = headY - e.Y + 0.18f;
                    if (h > 0.4f && h < 8f) return h;
                }
            }
            return HeightOf(id);
        }

        /// <summary>Conversa com NPC: esconde o próprio personagem (fica entre a câmera e o NPC) e os nomes.</summary>
        bool talking;
        public void SetConversation(int npcId, bool on)
        {
            talking = on;
            if (playerView != null) playerView.Visible = !on;
            if (ViewOf(npcId) is Node3D nv)
                foreach (var l in nv.FindChildren("*", "Label3D", true, false)) ((Label3D)l).Visible = !on;
        }

        // ---------------------------------------------------------------- sons
        string MonsterOf(int id) => Sim.Entities.TryGetValue(id, out var e) && e is MonsterEntity m ? m.Def.Id : null;

        void SoundHit(SimEvent ev, Vector3 at)
        {
            var sfx = Sfx.I;
            if (sfx == null) return;
            bool byPlayer = ev.Entity == Sim.Player?.Id, onPlayer = ev.Target == Sim.Player?.Id;
            if (byPlayer)
            {
                int at2 = Sim.Player.C.AttackType(Db);
                string kind = !ev.Hit.Hit ? "miss" : ev.Hit.Block ? "block" : ev.Hit.Crit ? "critical" : "hit";
                var id = sfx.Weapon(at2, kind);
                if (id == "" && kind != "hit") id = sfx.Weapon(at2, "hit");
                sfx.At(this, at, sfx.Weapon(at2, "swing"), 0.7f);
                sfx.At(this, at, id);
                sfx.Voice(Sim.Player.C.Gender, "attack", 0.35f);
                var mid = MonsterOf(ev.Target);
                if (mid != null && ev.Hit.Hit && !ev.Hit.Block) sfx.At(this, at, sfx.Monster(mid, "hurt"), 0.8f);
            }
            else
            {
                var mid = MonsterOf(ev.Entity);
                var av = ViewOf(ev.Entity);
                if (mid != null) sfx.At(this, av != null ? av.GlobalPosition : at, sfx.Monster(mid, "attack"));
                if (onPlayer && ev.Hit.Hit && !ev.Hit.Block)
                {
                    sfx.Play(sfx.Weapon(1, ev.Hit.Crit ? "critical" : "hit"), 0.6f);
                    sfx.Voice(Sim.Player.C.Gender, "hurt", 0.5f);
                }
                else if (onPlayer && ev.Hit.Block) sfx.Play(sfx.Weapon(1, "block"), 0.7f);
            }
        }

        void SoundDied(int id)
        {
            var sfx = Sfx.I;
            if (sfx == null) return;
            if (id == Sim.Player?.Id) { sfx.Voice(Sim.Player.C.Gender, "die"); return; }
            var mid = MonsterOf(id);
            var v = ViewOf(id);
            if (mid != null && v != null) sfx.At(this, v.GlobalPosition, sfx.Monster(mid, "die"));
        }

        void SoundSkill(SimEvent ev)
        {
            var sfx = Sfx.I;
            if (sfx == null || ev.Entity != Sim.Player?.Id) return;
            var id = sfx.Skill(ev.Value, "cast");
            if (id != "") sfx.Play(id, 0.9f);
            sfx.Voice(Sim.Player.C.Gender, "attack", 0.6f);
        }

        float stepT;
        void SoundSteps(float dt)
        {
            var p = Sim.Player;
            if (p == null || playerView == null || Sfx.I == null) return;
            bool moving = (p.Action == "move" || p.DirectMoving) && !p.Jumping;
            if (!moving) { stepT = 0.15f; return; }
            stepT -= dt;
            if (stepT > 0) return;
            stepT = p.Running ? 0.32f : 0.5f;
            Sfx.I.Footstep(null, Vector3.Zero, p.Running ? 0.3f : 0.2f);
        }

        static Mesh arrowMesh;
        static StandardMaterial3D arrowTrailMat;

        /// <summary>Flecha procedural: haste de madeira, ponta de ferro e penas (aponta para -Z, comprimento ~0,9 m).</summary>
        static Mesh ArrowMesh()
        {
            if (arrowMesh != null) return arrowMesh;
            var am = new ArrayMesh();
            void Add(PrimitiveMesh pm, Transform3D t, Color c)
            {
                var arrs = pm.GetMeshArrays();
                var v = (Vector3[])arrs[(int)Mesh.ArrayType.Vertex];
                var n = (Vector3[])arrs[(int)Mesh.ArrayType.Normal];
                for (int i = 0; i < v.Length; i++) { v[i] = t * v[i]; n[i] = (t.Basis * n[i]).Normalized(); }
                arrs[(int)Mesh.ArrayType.Vertex] = v; arrs[(int)Mesh.ArrayType.Normal] = n;
                am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrs);
                am.SurfaceSetMaterial(am.GetSurfaceCount() - 1, new StandardMaterial3D { AlbedoColor = c, Roughness = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
            }
            var toZ = new Basis(Vector3.Right, Mathf.Pi / 2);   // cilindros do Godot são em Y; deita em Z
            Add(new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.8f, RadialSegments = 6, Rings = 1 }, new Transform3D(toZ, Vector3.Zero), new Color(0.55f, 0.38f, 0.2f));
            Add(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.035f, Height = 0.12f, RadialSegments = 6, Rings = 1 }, new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(0, 0, -0.46f)), new Color(0.75f, 0.77f, 0.8f));
            for (int k = 0; k < 3; k++)
                Add(new BoxMesh { Size = new Vector3(0.004f, 0.06f, 0.14f) }, new Transform3D(new Basis(Vector3.Back, k * Mathf.Tau / 3), new Vector3(0, 0, 0.33f)).TranslatedLocal(new Vector3(0, 0.03f, 0)), new Color(0.92f, 0.9f, 0.85f));
            return arrowMesh = am;
        }

        /// <summary>
        /// PROJETO: arco e besta disparam uma flecha de verdade. Sai da arma e chega no peito do alvo no instante do acerto,
        /// com um rastro claro curto; ao chegar some (o efeito de acerto da skill/golpe aparece no alvo).
        /// </summary>
        void ThrowArrow(SimEvent ev)
        {
            if (ViewOf(ev.Entity) is not CharacterView cv) return;
            float hit = ev.Value / 1000f;
            int target = ev.Target;
            var tv0 = ViewOf(target);
            Vector3 hand = cv.WeaponModel != null && IsInstanceValid(cv.WeaponModel) ? cv.WeaponModel.GlobalPosition : cv.GlobalPosition + Vector3.Up * 1.2f;
            float dist0 = tv0 != null ? hand.DistanceTo(tv0.GlobalPosition) : 8f;
            float fly = Mathf.Clamp(dist0 / 28f, 0.06f, Mathf.Max(0.06f, hit * 0.7f));
            float leave = Mathf.Max(0, hit - fly);
            arrowTrailMat ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(1f, 0.95f, 0.8f, 0.35f),
            };
            Node3D arrow = null;
            Vector3 from = Vector3.Zero;
            var tw = CreateTween();
            tw.TweenInterval(leave);
            tw.TweenCallback(Callable.From(() =>
            {
                if (!IsInstanceValid(cv)) return;
                from = cv.WeaponModel != null && IsInstanceValid(cv.WeaponModel) ? cv.WeaponModel.GlobalPosition : cv.GlobalPosition + Vector3.Up * 1.2f;
                // a flecha sai um pouco à frente do arco, na altura do peito
                var fwd = cv.GlobalTransform.Basis.Z.Normalized();
                from = new Vector3(from.X, Mathf.Max(from.Y, cv.GlobalPosition.Y + 1.0f), from.Z) + fwd * 0.3f;
                arrow = new Node3D();
                arrow.AddChild(new MeshInstance3D { Mesh = ArrowMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                var trail = new MeshInstance3D
                {
                    Mesh = new QuadMesh { Size = new Vector2(0.05f, 1.2f), Orientation = PlaneMesh.OrientationEnum.Y },
                    Position = new Vector3(0, 0, 0.85f), MaterialOverride = arrowTrailMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                arrow.AddChild(trail);
                AddChild(arrow);
                arrow.GlobalPosition = from;
            }));
            tw.TweenMethod(Callable.From<float>(f =>
            {
                if (arrow == null || !IsInstanceValid(arrow)) return;
                var tv = ViewOf(target);
                var to = tv != null ? tv.GlobalPosition + Vector3.Up * Mathf.Min(1.1f, HeightOf(target) * 0.55f) : from + cv.GlobalTransform.Basis.Z * 8;
                float arc = 0.25f * Mathf.Min(1f, from.DistanceTo(to) / 10f);
                var pos = from.Lerp(to, f) + Vector3.Up * arc * 4 * f * (1 - f);
                var next = from.Lerp(to, Mathf.Min(1, f + 0.05f)) + Vector3.Up * arc * 4 * Mathf.Min(1, f + 0.05f) * (1 - Mathf.Min(1, f + 0.05f));
                arrow.GlobalPosition = pos;
                var dir = next - pos;
                if (dir.LengthSquared() < 1e-6f) dir = to - from;
                if (dir.LengthSquared() > 1e-6f) arrow.LookAt(pos + dir, Mathf.Abs(dir.Normalized().Y) > 0.98f ? Vector3.Right : Vector3.Up);
            }), 0f, 1f, fly);
            tw.TweenCallback(Callable.From(() => { if (arrow != null && IsInstanceValid(arrow)) arrow.QueueFree(); }));
        }

        static StandardMaterial3D spectreMat;

        /// <summary>
        /// PROJETO: a Atalanta arremessa um espectro do dardo. Uma cópia translúcida e brilhante da arma sai da mão
        /// um pouco antes do golpe e voa até o peito do alvo, chegando no instante do acerto; some num clarão.
        /// </summary>
        void ThrowSpectre(SimEvent ev)
        {
            if (ViewOf(ev.Entity) is not CharacterView cv || cv.WeaponModel == null || !IsInstanceValid(cv.WeaponModel)) return;
            float hit = ev.Value / 1000f, leave = hit * 0.55f, fly = Mathf.Max(0.08f, hit - leave);
            int target = ev.Target;
            spectreMat ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(0.45f, 0.85f, 1f, 0.85f), NoDepthTest = false,
            };
            var tw = CreateTween();
            Node3D ghost = null;
            Vector3 from = Vector3.Zero, to = Vector3.Zero;
            tw.TweenInterval(leave);
            tw.TweenCallback(Callable.From(() =>
            {
                if (!IsInstanceValid(cv.WeaponModel)) return;
                ghost = (Node3D)cv.WeaponModel.Duplicate();
                foreach (var mi in ghost.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                    mi.MaterialOverride = spectreMat;
                AddChild(ghost);
                ghost.GlobalTransform = cv.WeaponModel.GlobalTransform;
                ghost.Scale *= 1.15f;
                from = ghost.GlobalPosition;
                var tv = ViewOf(target);
                to = tv != null ? tv.GlobalPosition + Vector3.Up * Mathf.Min(1.1f, HeightOf(target) * 0.5f) : from + (-cv.GlobalTransform.Basis.Z) * 6;
                // aponta o eixo mais comprido da arma (o cabo) para o alvo
                var aabb = new Aabb();
                bool first = true;
                foreach (var mi in ghost.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                {
                    var b = ghost.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.GetAabb();
                    aabb = first ? b : aabb.Merge(b); first = false;
                }
                var sz = aabb.Size;
                Vector3 axis = sz.X >= sz.Y && sz.X >= sz.Z ? Vector3.Right : sz.Y >= sz.Z ? Vector3.Up : Vector3.Back;
                var cur = (ghost.GlobalTransform.Basis * axis).Normalized();
                var dir = (to - from).Normalized();
                if (cur.Dot(dir) < 0) cur = -cur;
                var rot = new Quaternion(cur, dir);
                ghost.GlobalTransform = new Transform3D(new Basis(rot) * ghost.GlobalTransform.Basis, from);
            }));
            tw.TweenMethod(Callable.From<float>(f =>
            {
                if (ghost == null || !IsInstanceValid(ghost)) return;
                ghost.GlobalPosition = from.Lerp(to, f) + Vector3.Up * 0.35f * f * (1 - f);
            }), 0f, 1f, fly);
            tw.TweenCallback(Callable.From(() =>
            {
                if (ghost == null || !IsInstanceValid(ghost)) return;
                var fade = CreateTween();
                fade.TweenProperty(ghost, "scale", ghost.Scale * 1.8f, 0.15f);
                fade.Parallel().TweenMethod(Callable.From<float>(a => { if (IsInstanceValid(ghost)) foreach (var mi in ghost.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.Transparency = a; }), 0f, 1f, 0.15f);
                fade.TweenCallback(Callable.From(() => { if (IsInstanceValid(ghost)) ghost.QueueFree(); }));
            }));
        }

        void ShowHit(SimEvent ev)
        {
            var tv = ViewOf(ev.Target);
            if (tv == null) return;
            var chest = tv.GlobalPosition + Vector3.Up * Mathf.Min(1.2f, HeightOf(ev.Target) * 0.5f);
            SoundHit(ev, chest);
            bool onPlayer = ev.Target == Sim.Player.Id;
            if (!ev.Hit.Hit) FloatText(chest, onPlayer ? "Esquivou" : "Errou", new Color(0.8f, 0.8f, 0.8f));
            else if (ev.Hit.Block) FloatText(chest, "Bloqueou", new Color(0.6f, 0.8f, 1f));
            else
            {
                var av = ViewOf(ev.Entity);
                float hitYaw = av != null ? av.GlobalRotation.Y : float.NaN;
                // golpe comum: faísca rápida (~0,35 s); crítico: estouro maior (~0,5 s); os dois com impacto e somem sozinhos
                bool plain = string.IsNullOrEmpty(ev.Fx);
                // golpe recebido (PROJETO): mesmo tempo curto do golpe que você dá, mas em vermelho para diferenciar
                bool quick = plain || onPlayer;
                Fx.Spawn(this, plain ? FxHit : ev.Fx, chest, null, onPlayer ? 0.85f : 1f, false, hitYaw, false, quick ? HitFxSpeed : 1.4f,
                         quick ? 0.35f * HitFxSpeed : Fx.DefaultMaxTime, quick, onPlayer ? new Color(1f, 0.38f, 0.32f) : (Color?)null);
                if (ev.Hit.Crit)
                {
                    var w = Sim.Player.C.Weapon(Db);
                    Fx.Spawn(this, w != null && w.Kind.EndsWith("sword") ? FxCritSword : FxCritBare, chest, null, 0.8f, false, float.NaN, false, HitFxSpeed, 0.5f * HitFxSpeed, true);
                    FloatText(chest, ev.Hit.Damage + "!", new Color(1, 0.55f, 0.1f), 1.4f);
                }
                else FloatText(chest, ev.Hit.Damage.ToString(), onPlayer ? new Color(1, 0.3f, 0.3f) : new Color(1, 0.95f, 0.6f));
            }
            if (onPlayer && selected == null && Sim.Player.Target == null && Sim.Entities.TryGetValue(ev.Entity, out var att)) Select(att);
        }

        /// <summary>PROJETO: números e avisos de golpe meio transparentes, para não tampar os personagens.</summary>
        const float FloatAlpha = 0.45f;

        public void FloatText(Vector3 at, string txt, Color c, float size = 1f)
        {
            var l = new Label3D
            {
                Text = txt, Modulate = new Color(c, FloatAlpha), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true,
                FontSize = (int)(56 * size), PixelSize = 0.006f, OutlineSize = 12, Font = RichTip.TitleFont,   // Morris Roman em todo o combate (PROJETO)
                OutlineModulate = new Color(0.08f, 0.04f, 0f, 0.45f),
            };
            AddChild(l);
            // sai de um lado um pouco aleatório, estoura (maior no crítico), sobe rápido e some em ~0,55 s
            var side = new Vector3((float)GD.RandRange(-0.35, 0.35), 0, (float)GD.RandRange(-0.15, 0.15));
            l.GlobalPosition = at + side * 0.3f;
            bool big = size > 1.1f;
            l.Scale = Vector3.One * (big ? 1.9f : 1.35f);
            var tw = CreateTween();
            tw.TweenProperty(l, "scale", Vector3.One, big ? 0.14 : 0.1).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw.Parallel().TweenProperty(l, "global_position", at + side + Vector3.Up * (big ? 0.9f : 0.7f), 0.55).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.Parallel().TweenProperty(l, "modulate:a", 0.0, 0.25).SetDelay(0.3);
            tw.TweenCallback(Callable.From(l.QueueFree));
        }

        public void Bubble(int entity, string text)
        {
            var v = ViewOf(entity);
            if (v == null || string.IsNullOrEmpty(text)) return;
            var l = new Label3D
            {
                Text = text, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Font = OrigView.UiFont, FontSize = 30, PixelSize = 0.006f,
                OutlineSize = 8, Width = 420, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Position = new Vector3(0, HeightOf(entity) + 0.9f, 0), Modulate = new Color(1, 1, 0.85f),
            };
            v.AddChild(l);
            GetTree().CreateTimer(5).Timeout += () => { if (IsInstanceValid(l)) l.QueueFree(); };
        }

        /// <summary>Falas originais estão em coreano: usa a tradução de data/texts_pt.json quando existe.</summary>
        public string Translate(string ko) => Db.Text("ko:" + ko, ko).Replace("<USERNAME>", Game.I?.Current?.Name ?? "viajante");

        public string Greeting(NpcDef d)
        {
            string g = Db.Text("npc:" + d.Id, "");
            if (g != "") return g;
            if (d.SpeechKo.Count > 0) { var t = Translate(d.SpeechKo[0]); if (t != d.SpeechKo[0]) return t; }
            return Db.Text("role:" + d.Role, "Olá, viajante.");
        }

        // ================================================================ seleção / entrada
        public void Select(Entity e)
        {
            selected = e;
            if (selectFx != null && IsInstanceValid(selectFx)) selectFx.QueueFree();
            selectFx = null;
            if (e is MonsterEntity && ViewOf(e.Id) is Node3D v)
                selectFx = Fx.Spawn(this, FxSelect, v.GlobalPosition + Vector3.Up * 0.05f, v, Mathf.Max(1, e.Radius / 0.6f), true);
            if (!(e is MonsterEntity)) Hud.HideTarget();
        }

        Entity PickAt(Vector2 screen)
        {
            var cam = GetViewport().GetCamera3D();
            Entity best = null;
            float bestD = PickRadiusPx;
            foreach (var e in Sim.Entities.Values)
            {
                if ((e is PlayerEntity pe && !pe.Remote) || e.Dead || !e.Visible) continue;
                float up = e is GroundItem ? 0.3f : e is CollectNode ? 0.4f : Mathf.Min(1f, HeightOf(e.Id) * 0.5f);
                var c = new Vector3(e.X, e.Y + up, e.Z);
                if (cam.IsPositionBehind(c)) continue;
                float d = cam.UnprojectPosition(c).DistanceTo(screen);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public override void _UnhandledInput(InputEvent ev)
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                if (Hud.MouseOverUi()) return;
                Click(mb.Position);
            }
            else if (ev is InputEventKey kr && !kr.Pressed && kr.Keycode == Key.Tab && tabDown > 0)
            {
                if (Time.GetTicksMsec() - tabDown < 300) TargetNext();
                tabDown = 0;
            }
            else if (ev is InputEventKey k && k.Pressed && !k.Echo)
            {
                // barra de atalhos: teclas configuráveis (opções → Atalhos); vêm antes das outras teclas
                int hk = KeyBinds.SlotOf(k);
                if (hk >= 0) { UseHotbar(hk); GetViewport().SetInputAsHandled(); return; }
                switch (k.Keycode)
                {
                    case Key.R: Sim.Player.Running = !Sim.Player.Running; Hud.Log("Correr: " + (Sim.Player.Running ? "sim" : "não")); break;
                    case Key.T: HourOffset += 3; UpdateDayLight(); Hud.Log($"Hora: {Hud.ClockText(Hour)}"); break;
                    case Key.I: Hud.Toggle(Hud.InvWin); break;
                    case Key.C: Hud.Toggle(Hud.CharWin); break;
                    case Key.K: Hud.ToggleSkillTree(); break;
                    case Key.V: Hud.ToggleWarp(); break;
                    // modo GM: ' liga/desliga o voo (no teclado ABNT2 o ' fica na tecla à esquerda do 1)
                    case Key.Apostrophe: case Key.Quoteleft:
                        if (Sim.Player.C.GmOn) Hud.Log(Sim.SetFlying(!Sim.Player.Flying));
                        break;
                    case Key.Escape: Hud.Escape(); break;
                    case Key.F10: Save(); Game.I.BackToMenu(); break;
                    case Key.O: Hud.Toggle(Hud.SettingsWin); break;
                    case Key.M: Hud.ToggleMap(); break;
                    case Key.L: Hud.ToggleQuests(); break;
                    case Key.N: Hud.ToggleMinimap(); break;
                    case Key.P: Hud.ToggleCommunity(); break;
                    case Key.Equal: case Key.KpAdd: Hud.Minimap.Zoom(-1); break;
                    case Key.Minus: case Key.KpSubtract: Hud.Minimap.Zoom(+1); break;
                    case Key.Tab: tabDown = Time.GetTicksMsec(); break;   // soltar rápido: próximo alvo; segurar: nomes dos itens no chão
                    case Key.Space: { var why = Sim.CmdJump(); if (why != "") Hud.Log(why); } break;
                    case Key.F: ActOnNearest(); break;
                    case Key.Y: Sim.CmdSwapWeapons(); break;
                    default: break;
                }
            }
        }

        // ================================================================ teclado (WASD)
        /// <summary>WASD/setas relativas à câmera. Vira um comando de direção para o núcleo.</summary>
        void ReadMovementKeys()
        {
            if (Sim?.Player == null) return;
            bool typing = GetViewport().GuiGetFocusOwner() is LineEdit;
            float f = 0, r = 0;
            if (!typing)
            {
                if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) f += 1;
                if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) f -= 1;
                if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) r += 1;
                if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) r -= 1;
            }
            var fwd = Rig.Forward2D();
            var right = new Vector2(-fwd.Y, fwd.X);
            var dir = fwd * f + right * r;
            Sim.CmdDirect(dir.X, dir.Y);
            Rig.PlayerWalkingForward = f > 0 && r == 0;
            if (dir.LengthSquared() > 0 && Hud.OpenNpc != null) Hud.CloseNpcWindows();
        }

        /// <summary>Tab: seleciona o próximo monstro vivo mais perto (bom para quem joga no teclado).</summary>
        void TargetNext()
        {
            var p = Sim.Player;
            var list = Sim.Entities.Values.OfType<MonsterEntity>().Where(m => !m.Dead && m.Visible && p.Dist(m) < 25)
                .OrderBy(m => p.Dist(m)).ToList();
            if (list.Count == 0) { Hud.Log("Nenhum monstro por perto."); return; }
            int i = selected is MonsterEntity cur ? list.IndexOf(cur) : -1;
            Select(list[(i + 1) % list.Count]);
        }

        /// <summary>F: ataca o alvo selecionado, ou fala com o NPC / pega o item mais perto.</summary>
        void ActOnNearest()
        {
            var p = Sim.Player;
            if (selected is MonsterEntity m && !m.Dead) { Sim.CmdAttack(m.Id); return; }
            var near = Sim.Entities.Values.Where(e => (e is NpcEntity || e is GroundItem || e is CollectNode) && p.Dist(e) < 4)
                .OrderBy(e => p.Dist(e)).FirstOrDefault();
            if (near != null) { Sim.CmdInteract(near.Id); return; }
            TargetNext();
            if (selected is MonsterEntity m2) Sim.CmdAttack(m2.Id);
        }

        public void Click(Vector2 screen)
        {
            var hit = PickAt(screen);
            switch (hit)
            {
                case MonsterEntity m: Select(m); Sim.CmdAttack(m.Id); break;
                case PlayerEntity rp when rp.Remote: Hud.ShowPlayerMenu(rp); break;
                case GroundItem g: Sim.CmdInteract(g.Id); break;
                case NpcEntity n: Sim.CmdInteract(n.Id); break;
                case CollectNode cn: Sim.CmdInteract(cn.Id); break;
                default:
                    var cam = GetViewport().GetCamera3D();
                    var p = RaycastGround(cam.ProjectRayOrigin(screen), cam.ProjectRayNormal(screen));
                    if (p.HasValue)
                    {
                        Fx.Spawn(this, FxClick, p.Value + Vector3.Up * 0.03f);
                        Sim.CmdMove(p.Value.X, p.Value.Z);
                    }
                    break;
            }
        }

        Vector3? RaycastGround(Vector3 o, Vector3 d)
        {
            Vector3 prev = o;
            for (float t = 0.5f; t < 400; t += 0.5f)
            {
                var p = o + d * t;
                if (p.Y <= Grid.HeightAt(p.X, p.Z))
                {
                    Vector3 lo = prev, hi = p;
                    for (int i = 0; i < 12; i++)
                    {
                        var mid = (lo + hi) * 0.5f;
                        if (mid.Y <= Grid.HeightAt(mid.X, mid.Z)) hi = mid; else lo = mid;
                    }
                    return hi;
                }
                prev = p;
            }
            return null;
        }

        public void UseHotbar(int i)
        {
            string h = Sim.Player.C.Hotbar[i] ?? "";
            if (h.StartsWith("skill:"))
            {
                var why = Sim.CmdSkill(int.Parse(h.Substring(6)), selected?.Id ?? 0);
                if (!string.IsNullOrEmpty(why)) Hud.Log(why);
            }
            else if (h.StartsWith("item:"))
            {
                int idx = Sim.Player.C.Inventory.IndexOf(h.Substring(5));
                if (idx >= 0) Sim.CmdUseItem(idx); else Hud.Log("Acabou: " + Db.Item(h.Substring(5))?.Name);
            }
        }

        public void Travel(int portId)
        {
            var why = Sim.CmdTravel(portId);
            if (why != "") Hud.Log(why);
        }

        static string RemoteTag(PlayerEntity p) => p.Clan != "" ? $"{p.Name}\n<{p.Clan}>" : p.Name;

        void DoTravel()
        {
            Game.I.Save();
            var tree = GetTree();
            if (tree.CurrentScene == this) Game.I.LoadWorld();
            else
            {
                // (testes) mundo criado à mão: troca no mesmo pai
                var parent = GetParent();
                QueueFree();
                parent.AddChild(GD.Load<PackedScene>("res://scenes/world.tscn").Instantiate());
            }
        }
    }
}
