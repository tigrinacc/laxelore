using System.Collections.Generic;
using System.Linq;
using Godot;
using LaxeLore.Core.Data;
using CoreJson = LaxeLore.Core.Data.Json;

namespace LaxeLore
{
    /// <summary>Volumes (0..1) salvos em user://audio.json.</summary>
    public sealed class AudioSettings
    {
        public float Master = 1f, Music = 0.6f, Effects = 0.9f, Voice = 0.9f;
        const string Path = "user://audio.json";

        public static AudioSettings Load()
        {
            var s = new AudioSettings();
            if (!FileAccess.FileExists(Path)) return s;
            try
            {
                var o = CoreJson.Parse(FileAccess.GetFileAsString(Path));
                s.Master = (float)J.Num(o, "master", s.Master);
                s.Music = (float)J.Num(o, "music", s.Music);
                s.Effects = (float)J.Num(o, "effects", s.Effects);
                s.Voice = (float)J.Num(o, "voice", s.Voice);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
            f?.StoreString(CoreJson.Write(new Dictionary<string, object> { ["master"] = Master, ["music"] = Music, ["effects"] = Effects, ["voice"] = Voice }, true));
        }
    }

    /// <summary>
    /// Músicas e sons originais (resource/Sound → assets/sound, mapa em data/sounds.json, gerado por
    /// tools/build_sounds.py). Fica pendurado no autoload Game, então a música continua entre as cenas.
    /// Barramentos: Music, Fx, Voice (volumes nas opções, tecla O).
    /// </summary>
    public partial class Sfx : Node
    {
        public static Sfx I { get; private set; }
        public AudioSettings S = AudioSettings.Load();
        object root;
        readonly Dictionary<string, string> files = new Dictionary<string, string>();
        readonly Dictionary<string, AudioStream> cache = new Dictionary<string, AudioStream>();
        AudioStreamPlayer musicA, musicB;
        string musicId = "";
        float fade;
        readonly List<AudioStreamPlayer> pool = new List<AudioStreamPlayer>();
        readonly RandomNumberGenerator rng = new RandomNumberGenerator();
        readonly Dictionary<string, ulong> lastPlay = new Dictionary<string, ulong>();
        int voiceTurn;

        public override void _EnterTree()
        {
            I = this;
            ProcessMode = ProcessModeEnum.Always;
            foreach (var b in new[] { "Music", "Fx", "Voice" })
                if (AudioServer.GetBusIndex(b) < 0)
                {
                    AudioServer.AddBus();
                    int i = AudioServer.BusCount - 1;
                    AudioServer.SetBusName(i, b);
                    AudioServer.SetBusSend(i, "Master");
                }
            ApplyVolumes();
            if (FileAccess.FileExists("res://data/sounds.json"))
            {
                root = CoreJson.Parse(FileAccess.GetFileAsString("res://data/sounds.json"));
                var fo = J.Obj(root, "files");
                if (fo != null) foreach (var kv in fo) files[kv.Key] = kv.Value as string ?? "";
            }
            musicA = new AudioStreamPlayer { Bus = "Music" };
            musicB = new AudioStreamPlayer { Bus = "Music" };
            AddChild(musicA);
            AddChild(musicB);
            for (int i = 0; i < 12; i++)
            {
                var p = new AudioStreamPlayer { Bus = "Fx" };
                AddChild(p);
                pool.Add(p);
            }
        }

        public void ApplyVolumes()
        {
            void Set(string bus, float v) { int i = AudioServer.GetBusIndex(bus); if (i >= 0) { AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(0.0001f, v))); AudioServer.SetBusMute(i, v <= 0.001f); } }
            Set("Master", S.Master);
            Set("Music", S.Music);
            Set("Fx", S.Effects);
            Set("Voice", S.Voice);
        }

        public AudioStream Stream(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cache.TryGetValue(id, out var s)) return s;
            s = files.TryGetValue(id, out var path) && ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
            cache[id] = s;
            return s;
        }

        // ---------------------------------------------------------------- música
        public void PlayMusic(int id) => PlayMusic(id.ToString());

        public void PlayMusic(string id)
        {
            if (id == musicId) return;
            var st = Stream(id);
            if (st == null) return;
            if (st is AudioStreamMP3 mp3) mp3.Loop = true;
            if (st is AudioStreamOggVorbis ogg) ogg.Loop = true;
            musicId = id;
            // troca suave: a atual vai para B e some; a nova entra em A
            (musicA, musicB) = (musicB, musicA);
            musicA.Stream = st;
            musicA.VolumeDb = -40;
            musicA.Play();
            fade = 0;
        }

        public void FrontMusic() => PlayMusic(J.Int(J.Obj(root, "bgm"), "front", 32901));

        public void MapMusic(int mapId)
        {
            var maps = J.Obj(J.Obj(root, "bgm"), "maps");
            int id = J.Int(maps, mapId.ToString());
            if (id <= 0 && Game.I?.Db?.Maps.TryGetValue(mapId, out var md) == true) id = md.Bgm;
            if (id > 0) PlayMusic(id);
        }

        public override void _Process(double delta)
        {
            if (fade < 1)
            {
                fade = Mathf.Min(1, fade + (float)delta / 1.5f);
                musicA.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.0001f, fade));
                musicB.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.0001f, 1 - fade));
                if (fade >= 1) musicB.Stop();
            }
        }

        // ---------------------------------------------------------------- efeitos
        /// <summary>Toca um som "na tela" (interface, o próprio jogador).</summary>
        public void Play(string id, float volume = 1f, string bus = "Fx", float pitch = 1f)
        {
            var st = Stream(id);
            if (st == null) return;
            // o mesmo som várias vezes no mesmo instante vira barulho: segura 60 ms
            ulong now = Time.GetTicksMsec();
            if (lastPlay.TryGetValue(id, out var t) && now - t < 60) return;
            lastPlay[id] = now;
            var p = pool.FirstOrDefault(x => !x.Playing) ?? pool[0];
            p.Stream = st;
            p.Bus = bus;
            p.VolumeDb = Mathf.LinearToDb(volume);
            p.PitchScale = pitch;
            p.Play();
        }

        /// <summary>Som num ponto do mundo (monstros, golpes, passos de outros).</summary>
        public void At(Node3D parent, Vector3 pos, string id, float volume = 1f, string bus = "Fx")
        {
            var st = Stream(id);
            if (st == null || parent == null || !parent.IsInsideTree()) return;
            ulong now = Time.GetTicksMsec();
            string key = id + "@" + (int)pos.X + "," + (int)pos.Z;
            if (lastPlay.TryGetValue(key, out var t) && now - t < 60) return;
            lastPlay[key] = now;
            var p = new AudioStreamPlayer3D
            {
                Stream = st, Bus = bus, UnitSize = 6f, MaxDistance = 45f, VolumeDb = Mathf.LinearToDb(volume),
                PitchScale = rng.RandfRange(0.96f, 1.04f), AttenuationFilterCutoffHz = 20500,
            };
            parent.AddChild(p);
            p.GlobalPosition = pos;
            p.Finished += p.QueueFree;
            p.Play();
        }

        public string Pick(List<string> ids) => ids == null || ids.Count == 0 ? "" : ids[rng.RandiRange(0, ids.Count - 1)];

        List<string> Strs(object o, string k) => J.Strs(o, k);

        // ---------------------------------------------------------------- atalhos usados pelo jogo
        public void Ui(string key, float volume = 0.8f)
        {
            var id = J.Str(J.Obj(root, "ui"), key);
            if (id != "") Play(id, volume);
        }

        /// <summary>Voz do personagem (ataque, dor, morte): sequência como no original (0x4bb8f0).</summary>
        public void Voice(string gender, string kind, float chance = 1f)
        {
            if (rng.Randf() > chance) return;
            var list = Strs(J.Obj(J.Obj(root, "voice"), gender == "man" ? "man" : "woman"), kind);
            if (list.Count == 0) return;
            Play(list[voiceTurn++ % list.Count], 0.9f, "Voice");
        }

        public void Footstep(Node3D parent, Vector3 pos, float volume = 0.35f)
        {
            var id = Pick(Strs(root, "footsteps"));
            if (parent == null) Play(id, volume); else At(parent, pos, id, volume);
        }

        /// <summary>Sons de arma: swing, hit, critical, block, miss — pelo tipo de ataque do jogador.</summary>
        public string Weapon(int attackType, string kind)
        {
            var g = J.Str(J.Obj(root, "attack_group"), attackType.ToString(), "1");
            return J.Str(J.Obj(J.Obj(root, "weapons"), g), kind);
        }

        public string Monster(string monsterId, string kind) => Pick(Strs(J.Obj(J.Obj(root, "monsters"), monsterId), kind));

        public string Skill(int skillId, string kind) => J.Str(J.Obj(J.Obj(root, "skills"), skillId.ToString()), kind);
    }
}
