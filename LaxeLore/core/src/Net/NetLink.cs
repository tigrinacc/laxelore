using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using LaxeLore.Core.Data;

namespace LaxeLore.Core.Net
{
    /// <summary>
    /// Uma conexão TCP do jogo online: cada mensagem é um objeto JSON numa linha (campo "t" = tipo).
    /// A leitura roda numa thread e enfileira; quem usa chama <see cref="Poll"/> no próprio laço.
    /// Serve tanto para o cliente quanto para o servidor.
    /// </summary>
    public sealed class NetLink : IDisposable
    {
        public const int DefaultPort = 7171;
        public const int Version = 1;

        readonly TcpClient tcp;
        readonly NetworkStream stream;
        readonly ConcurrentQueue<Dictionary<string, object>> inbox = new ConcurrentQueue<Dictionary<string, object>>();
        readonly object sendLock = new object();
        readonly Thread reader;
        volatile bool closed;
        public string Error = "";
        /// <summary>Uso livre de quem tem a conexão (o servidor guarda aqui o jogador).</summary>
        public object Tag;
        public bool Connected => !closed && tcp.Connected;

        public NetLink(TcpClient client)
        {
            tcp = client;
            tcp.NoDelay = true;
            stream = tcp.GetStream();
            reader = new Thread(ReadLoop) { IsBackground = true, Name = "NetLink" };
            reader.Start();
        }

        public static NetLink Connect(string host, int port = DefaultPort, int timeoutMs = 4000)
        {
            var c = new TcpClient();
            var ar = c.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs) || !c.Connected)
            {
                try { c.Close(); } catch { }
                throw new IOException($"Não conectou em {host}:{port}.");
            }
            c.EndConnect(ar);
            return new NetLink(c);
        }

        void ReadLoop()
        {
            try
            {
                using (var r = new StreamReader(stream, new UTF8Encoding(false)))
                {
                    string line;
                    while (!closed && (line = r.ReadLine()) != null)
                    {
                        if (line.Length == 0) continue;
                        if (Json.Parse(line) is Dictionary<string, object> m) inbox.Enqueue(m);
                    }
                }
            }
            catch (Exception e) { if (!closed) Error = e.Message; }
            closed = true;
        }

        public void Send(Dictionary<string, object> msg)
        {
            if (closed) return;
            var bytes = Encoding.UTF8.GetBytes(Json.Write(msg).Replace("\n", " ") + "\n");
            try { lock (sendLock) stream.Write(bytes, 0, bytes.Length); }
            catch (Exception e) { Error = e.Message; closed = true; }
        }

        public void Send(string type, params object[] kv)
        {
            var m = new Dictionary<string, object> { ["t"] = type };
            for (int i = 0; i + 1 < kv.Length; i += 2) m[(string)kv[i]] = Box(kv[i + 1]);
            Send(m);
        }

        /// <summary>Números viram double (o leitor de JSON do núcleo só conhece double).</summary>
        public static object Box(object v) => v switch
        {
            int n => (double)n,
            long l => (double)l,
            float f => (double)f,
            _ => v,
        };

        public bool Poll(out Dictionary<string, object> msg) => inbox.TryDequeue(out msg);

        public void Dispose()
        {
            closed = true;
            try { stream.Close(); } catch { }
            try { tcp.Close(); } catch { }
        }
    }
}
