using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using LaxeLore.Core.Model;
using CoreJson = LaxeLore.Core.Data.Json;

namespace LaxeLore
{
    /// <summary>Lê arquivos do projeto Godot (res://) para o núcleo.</summary>
    public sealed class GodotFiles : IFileSource
    {
        public bool Exists(string p) => FileAccess.FileExists("res://" + p);
        public string ReadText(string p) => FileAccess.GetFileAsString("res://" + p);
        public byte[] ReadBytes(string p) => FileAccess.GetFileAsBytes("res://" + p);
    }

    /// <summary>
    /// Autoload "Game": dados do jogo, personagem atual e salvamento.
    /// Toda regra fica no núcleo (core/); aqui é só a ligação com o Godot.
    /// </summary>
    public partial class Game : Node
    {
        public static Game I { get; private set; }
        public GameDb Db;
        public Character Current;
        /// <summary>Jogo online (PROJETO): endereço do servidor ("" = jogar sozinho) e a conexão.</summary>
        public string ServerAddress = "";
        public LaxeLore.Core.Net.OnlineClient Net;
        /// <summary>Para onde a tela de entrada volta ("select", "server" ou vazio = login).</summary>
        public string FrontStart = "";
        /// <summary>Armazém da conta: compartilhado por todos os personagens deste computador.</summary>
        public Warehouse Storage = new Warehouse();
        const string WarehouseFile = "user://warehouse.json";
        public readonly IFileSource Files = new GodotFiles();
        const string SaveDir = "user://saves";

        public override void _EnterTree()
        {
            I = this;
            Db = GameDb.Load(Files);
            DirAccess.MakeDirRecursiveAbsolute(SaveDir);
            LoadWarehouse();
            AddChild(new Sfx { Name = "Sfx" });
            // PROJETO: fonte geral (White Storm com acentos) em tudo que não escolhe fonte: botões, campos, textos novos
            ThemeDB.FallbackFont = OrigView.UiFont;
            ThemeDB.GetDefaultTheme().DefaultFont = OrigView.UiFont;
            // opções gráficas (resolução, tela cheia, qualidade); os testes (-s) mantêm a janela que pediram
            var args = OS.GetCmdlineArgs();
            if (System.Array.IndexOf(args, "-s") < 0 && System.Array.IndexOf(args, "--script") < 0)
                Callable.From(() => GraphicsSettings.I.ApplyWindow(GetViewport())).CallDeferred();
        }

        void LoadWarehouse()
        {
            if (!FileAccess.FileExists(WarehouseFile)) return;
            try
            {
                Storage = Warehouse.FromJson(CoreJson.Parse(FileAccess.GetFileAsString(WarehouseFile)));
                if (Storage.Repair(Db)) SaveWarehouse();
            }
            catch (System.Exception e) { GD.PushWarning($"armazém inválido: {e.Message}"); Storage = new Warehouse(); }
        }

        public void SaveWarehouse()
        {
            using var f = FileAccess.Open(WarehouseFile, FileAccess.ModeFlags.Write);
            f?.StoreString(CoreJson.Write(Storage.ToJson(), true));
        }

        // --------------------------------------------------------------- salvamento
        public List<Character> ListSaves()
        {
            var outp = new List<Character>();
            using var d = DirAccess.Open(SaveDir);
            if (d == null) return outp;
            foreach (var f in d.GetFiles().Where(f => f.EndsWith(".json")).OrderBy(f => f))
            {
                try
                {
                    var c = Character.FromJson(CoreJson.Parse(FileAccess.GetFileAsString($"{SaveDir}/{f}")));
                    if (string.IsNullOrEmpty(c.Name)) continue;
                    if (c.Repair(Db)) { GD.Print($"save {f} de versão antiga: consertado"); Save(c); }
                    outp.Add(c);
                }
                catch (System.Exception e) { GD.PushWarning($"save inválido {f}: {e.Message}"); }
            }
            return outp;
        }

        static string FileFor(string name) => $"{SaveDir}/{name.ToLowerInvariant().Replace(' ', '_')}.json";

        public void Save(Character c = null)
        {
            c ??= Current;
            if (c == null) return;
            using var f = FileAccess.Open(FileFor(c.Name), FileAccess.ModeFlags.Write);
            f?.StoreString(CoreJson.Write(c.ToJson(), true));
            if (c == Current) SaveWarehouse();
        }

        public bool Exists(string name) => FileAccess.FileExists(FileFor(name));

        /// <summary>Apaga o save. RemoveAbsolute precisa do caminho real do disco (user:// não funciona).</summary>
        public bool Delete(string name)
        {
            var path = ProjectSettings.GlobalizePath(FileFor(name));
            var err = DirAccess.RemoveAbsolute(path);
            if (err != Error.Ok) GD.PushError($"Não consegui apagar {path}: {err}");
            if (Current != null && string.Equals(Current.Name, name, System.StringComparison.OrdinalIgnoreCase)) Current = null;
            return err == Error.Ok && !FileAccess.FileExists(FileFor(name));
        }

        public void Play(Character c)
        {
            Current = c;
            c.Repair(Db);
            Save();
            LoadWorld();
        }

        public void BackToMenu()
        {
            Save();
            Disconnect();
            GetTree().ChangeSceneToFile("res://scenes/main.tscn");
        }

        public void Disconnect()
        {
            Net?.Dispose();
            Net = null;
        }

        /// <summary>
        /// Conecta ao servidor com o personagem atual (espera a resposta por até 4 s). "" = conectou; senão o motivo.
        /// O endereço é "host" ou "host:porta" (porta padrão 7171).
        /// </summary>
        public string ConnectOnline()
        {
            if (ServerAddress == "") return "sem servidor";
            if (Net != null && Net.Connected && Net.Sim?.Player?.C == Current) return "";
            Disconnect();
            string host = ServerAddress; int port = LaxeLore.Core.Net.NetLink.DefaultPort;
            int k = host.LastIndexOf(':');
            if (k > 0 && int.TryParse(host.Substring(k + 1), out int pp)) { port = pp; host = host.Substring(0, k); }
            var net = new LaxeLore.Core.Net.OnlineClient(Db);
            var why = net.Connect(host, port, Current);
            if (why == "") why = net.WaitWelcome();
            if (why != "") { net.Dispose(); return why; }
            Net = net;
            return "";
        }

        public override void _ExitTree() => Disconnect();

        // --------------------------------------------------------------- conta e carregamento
        const string AccountFile = "user://account.txt";
        public string Account
        {
            get => FileAccess.FileExists(AccountFile) ? FileAccess.GetFileAsString(AccountFile).Trim() : "jogador";
            set { using var f = FileAccess.Open(AccountFile, FileAccess.ModeFlags.Write); f?.StoreString(value ?? ""); }
        }

        /// <summary>
        /// Tela de carregamento original (INTER_LOAD_GROUP: fundo Bg_Loading + barra) enquanto o
        /// mapa (.glb) carrega numa thread; depois troca para o mundo.
        /// </summary>
        CanvasLayer loadLayer;
        UiGauge loadGauge;
        string loadMap;
        Resource loadedMap;   // mantém o mapa no cache até o mundo usar
        double loadT;

        public void LoadWorld()
        {
            if (!Db.Maps.TryGetValue(Current.MapId, out var map)) map = Db.Maps.Values.First();
            loadMap = $"res://assets/maps/{map.Folder}.glb";
            ShowLoading();
            ResourceLoader.LoadThreadedRequest(loadMap, "", true);
            loadT = 0;
            SetProcess(true);
        }

        void ShowLoading()
        {
            OrigUiDb.Load();
            if (loadLayer == null)
            {
                loadLayer = new CanvasLayer { Layer = 100 };
                AddChild(loadLayer);
                var screen = new UiScreen();
                loadLayer.AddChild(screen);
                var back = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Stop };
                back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                loadLayer.AddChild(back);
                loadLayer.MoveChild(back, 0);
                var v = OrigView.Build("INTER_LOAD_GROUP");
                screen.AddChild(v);
                loadGauge = v.N<UiGauge>("INTER_LOADING_GAGE");
            }
            loadLayer.Visible = true;
            if (loadGauge != null) loadGauge.Value = 0;
        }

        public void HideLoading()
        {
            if (loadLayer != null) loadLayer.Visible = false;
            loadedMap = null;
        }

        public override void _Process(double delta)
        {
            if (loadMap == null) { SetProcess(false); return; }
            loadT += delta;
            var prog = new Godot.Collections.Array();
            var st = ResourceLoader.LoadThreadedGetStatus(loadMap, prog);
            float p = prog.Count > 0 ? (float)(double)prog[0] : 0;
            if (loadGauge != null) loadGauge.Value = Mathf.Max(loadGauge.Value, p * 0.9f);
            if (st == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                loadedMap = ResourceLoader.LoadThreadedGet(loadMap);
                loadMap = null;
                if (loadGauge != null) loadGauge.Value = 0.95f;
                GetTree().ChangeSceneToFile("res://scenes/world.tscn");
            }
            else if (st == ResourceLoader.ThreadLoadStatus.Failed || st == ResourceLoader.ThreadLoadStatus.InvalidResource)
            {
                loadMap = null;
                GetTree().ChangeSceneToFile("res://scenes/world.tscn");
            }
        }

        public string T(string key, string fallback = "") => Db.Text(key, fallback);
    }
}
