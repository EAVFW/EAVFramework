using Npgsql;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace EAVFramework.UnitTest.ManifestTests
{
    /// <summary>
    /// Lets apps connect and tells them its version, as a PostgreSQL server does, and closes the connection when they ask
    /// for something. So no old server is needed to see what an app does with one.
    /// </summary>
    internal sealed class PostgreSqlServerStub : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly string _version;
        private readonly Task _running;

        public PostgreSqlServerStub(string version)
        {
            _version = version;
            _listener.Start();
            _running = RunAsync();
        }

        public string ConnectionString => new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port,
            Username = "app",
            Pooling = false,
            SslMode = SslMode.Disable,
            ServerCompatibilityMode = ServerCompatibilityMode.NoTypeLoading
        }.ConnectionString;

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            await _running;
        }

        private async Task RunAsync()
        {
            while (true)
            {
                try
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    await AnswerAsync(client.GetStream());
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    // The listener has stopped, while it waited or before it could wait again.
                    return;
                }
                catch (IOException)
                {
                    // The app has closed the connection.
                }
            }
        }

        private async Task AnswerAsync(Stream stream)
        {
            var length = new byte[4];
            await stream.ReadExactlyAsync(length);
            await stream.ReadExactlyAsync(new byte[BinaryPrimitives.ReadInt32BigEndian(length) - length.Length]);

            await SendAsync(stream, 'R', new byte[4]); // no password is needed
            await SendAsync(stream, 'S', Encoding.ASCII.GetBytes($"server_version\0{_version}\0"));
            await SendAsync(stream, 'S', Encoding.ASCII.GetBytes("client_encoding\0UTF8\0"));
            await SendAsync(stream, 'Z', new[] { (byte)'I' }); // ready for a command

            await stream.ReadExactlyAsync(new byte[1]);
        }

        private static async Task SendAsync(Stream stream, char type, byte[] content)
        {
            var message = new byte[1 + 4 + content.Length];
            message[0] = (byte)type;
            BinaryPrimitives.WriteInt32BigEndian(message.AsSpan(1), 4 + content.Length);
            content.CopyTo(message, 5);
            await stream.WriteAsync(message);
        }
    }
}
