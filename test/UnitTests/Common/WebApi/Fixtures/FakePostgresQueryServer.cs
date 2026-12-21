using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace UnitTests.WebApi.Fixtures;

/// <summary>
/// Minimal in-process PostgreSQL v3 wire-protocol server enabling DB-free unit testing of
/// direct <see cref="Npgsql.NpgsqlCommand"/> execution against <see cref="Npgsql.NpgsqlDataSource"/>.
/// </summary>
internal sealed class FakePostgresQueryServer : IAsyncDisposable
{
    public sealed record ColumnDef(string Name, int TypeOid, short TypeSize);

    public sealed record QueryReply(IReadOnlyList<ColumnDef> Columns, IReadOnlyList<object?[]> Rows, string Tag);

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<string, IReadOnlyList<byte[]?>, QueryReply> _handler;
    private readonly ConcurrentQueue<(string Sql, IReadOnlyList<byte[]?> Params)> _recorded = new();
    private Task? _acceptLoop;

    public FakePostgresQueryServer(Func<string, IReadOnlyList<byte[]?>, QueryReply> handler)
    {
        _handler = handler;
    }

    public int Port { get; private set; }

    public string ConnectionString =>
        $"Host=127.0.0.1;Port={Port};Username=postgres;Database=test;SSL Mode=Disable;Pooling=false;Server Compatibility Mode=NoTypeLoading";

    public IReadOnlyList<(string Sql, IReadOnlyList<byte[]?> Params)> RecordedQueries => [.. _recorded];

    public void Start()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.ConfigureAwait(false);
            }
            catch
            {
                // Ignore shutdown exceptions.
            }
        }

        _cts.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleClientAsync(client, ct), ct);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        await using (NetworkStream stream = client.GetStream())
        {
            byte[] header = new byte[8];
            if (!await ReadExactAsync(stream, header, ct).ConfigureAwait(false))
                return;

            int startupLen = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(0, 4));
            int code = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4, 4));
            if (code is 80877103 or 80877104)
            {
                await stream.WriteAsync(new byte[] { (byte)'N' }, ct).ConfigureAwait(false);
                if (!await ReadExactAsync(stream, header, ct).ConfigureAwait(false))
                    return;

                startupLen = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(0, 4));
            }

            byte[] startupBody = new byte[startupLen - 8];
            if (!await ReadExactAsync(stream, startupBody, ct).ConfigureAwait(false))
                return;

            await WriteAuthOkAsync(stream, ct).ConfigureAwait(false);
            await WriteParamStatusAsync(stream, "server_version", "17.0", ct).ConfigureAwait(false);
            await WriteParamStatusAsync(stream, "client_encoding", "UTF8", ct).ConfigureAwait(false);
            await WriteParamStatusAsync(stream, "integer_datetimes", "on", ct).ConfigureAwait(false);
            await WriteBackendKeyDataAsync(stream, ct).ConfigureAwait(false);
            await WriteReadyForQueryAsync(stream, (byte)'I', ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);

            string currentSql = string.Empty;
            IReadOnlyList<byte[]?> currentParams = [];
            short[] currentFormatCodes = [];
            QueryReply? activeReply = null;
            bool rowDescSent = false;

            byte[] msgHeader = new byte[5];
            while (await ReadExactAsync(stream, msgHeader, ct).ConfigureAwait(false))
            {
                char msgType = (char)msgHeader[0];
                int len = BinaryPrimitives.ReadInt32BigEndian(msgHeader.AsSpan(1, 4));
                byte[] payload = new byte[len - 4];
                if (payload.Length > 0 && !await ReadExactAsync(stream, payload, ct).ConfigureAwait(false))
                    break;

                switch (msgType)
                {
                    case 'X':
                        return;

                    case 'P':
                        currentSql = ExtractParseQuery(payload);
                        activeReply = null;
                        rowDescSent = false;
                        await WriteSimpleFrameAsync(stream, '1', [], ct).ConfigureAwait(false);
                        break;

                    case 'B':
                        (currentFormatCodes, currentParams) = ParseBindMessage(payload);
                        activeReply = null;
                        _recorded.Enqueue((currentSql, currentParams));
                        await WriteSimpleFrameAsync(stream, '2', [], ct).ConfigureAwait(false);
                        break;

                    case 'D':
                        char descType = (char)payload[0];
                        if (descType == 'S')
                        {
                            byte[] paramDesc = new byte[2];
                            BinaryPrimitives.WriteInt16BigEndian(paramDesc, 0);
                            await WriteSimpleFrameAsync(stream, 't', paramDesc, ct).ConfigureAwait(false);
                        }

                        activeReply ??= _handler(currentSql, currentParams);
                        if (activeReply.Columns.Count > 0)
                        {
                            await WriteRowDescriptionAsync(stream, activeReply.Columns, currentFormatCodes, ct).ConfigureAwait(false);
                            rowDescSent = true;
                        }
                        else
                        {
                            await WriteSimpleFrameAsync(stream, 'n', [], ct).ConfigureAwait(false);
                            rowDescSent = false;
                        }
                        break;

                    case 'E':
                        activeReply ??= _handler(currentSql, currentParams);
                        if (activeReply.Columns.Count > 0 && !rowDescSent)
                        {
                            await WriteRowDescriptionAsync(stream, activeReply.Columns, currentFormatCodes, ct).ConfigureAwait(false);
                            rowDescSent = true;
                        }

                        foreach (object?[] row in activeReply.Rows)
                        {
                            await WriteDataRowAsync(stream, activeReply.Columns, row, currentFormatCodes, ct).ConfigureAwait(false);
                        }

                        await WriteCommandCompleteAsync(stream, activeReply.Tag, ct).ConfigureAwait(false);
                        activeReply = null;
                        rowDescSent = false;
                        break;

                    case 'C':
                        await WriteSimpleFrameAsync(stream, '3', [], ct).ConfigureAwait(false);
                        break;

                    case 'H':
                        await stream.FlushAsync(ct).ConfigureAwait(false);
                        break;

                    case 'S':
                        await WriteReadyForQueryAsync(stream, (byte)'I', ct).ConfigureAwait(false);
                        await stream.FlushAsync(ct).ConfigureAwait(false);
                        break;
                }
            }
        }
    }

    public static long DecodeInt64Param(byte[] raw)
        => BinaryPrimitives.ReadInt64BigEndian(raw);

    public static DateTimeOffset DecodeTimestamptzParam(byte[] raw)
    {
        long microsSincePgEpoch = BinaryPrimitives.ReadInt64BigEndian(raw);
        DateTimeOffset pgEpoch = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return pgEpoch.AddTicks(microsSincePgEpoch * 10L);
    }

    public static string DecodeTextParam(byte[] raw)
        => Encoding.UTF8.GetString(raw);

    private static string ExtractParseQuery(byte[] payload)
    {
        int pos = 0;
        while (pos < payload.Length && payload[pos] != 0)
            pos++;

        pos++;
        int start = pos;
        while (pos < payload.Length && payload[pos] != 0)
            pos++;

        return Encoding.UTF8.GetString(payload, start, pos - start);
    }

    private static (short[] ResultFormats, List<byte[]?> Params) ParseBindMessage(byte[] payload)
    {
        int pos = 0;
        while (payload[pos] != 0) pos++;
        pos++;
        while (payload[pos] != 0) pos++;
        pos++;

        short paramFmtCount = BinaryPrimitives.ReadInt16BigEndian(payload.AsSpan(pos, 2));
        pos += 2 + (paramFmtCount * 2);

        short paramCount = BinaryPrimitives.ReadInt16BigEndian(payload.AsSpan(pos, 2));
        pos += 2;

        List<byte[]?> parameters = new(paramCount);
        for (int i = 0; i < paramCount; i++)
        {
            int paramLen = BinaryPrimitives.ReadInt32BigEndian(payload.AsSpan(pos, 4));
            pos += 4;
            if (paramLen < 0)
            {
                parameters.Add(null);
            }
            else
            {
                parameters.Add(payload.AsSpan(pos, paramLen).ToArray());
                pos += paramLen;
            }
        }

        short resultFmtCount = BinaryPrimitives.ReadInt16BigEndian(payload.AsSpan(pos, 2));
        pos += 2;
        short[] resultFormats = new short[resultFmtCount];
        for (int i = 0; i < resultFmtCount; i++)
        {
            resultFormats[i] = BinaryPrimitives.ReadInt16BigEndian(payload.AsSpan(pos, 2));
            pos += 2;
        }

        return (resultFormats, parameters);
    }

    private static async Task WriteRowDescriptionAsync(NetworkStream stream, IReadOnlyList<ColumnDef> columns, short[] formatCodes, CancellationToken ct)
    {
        using MemoryStream ms = new();
        byte[] countBytes = new byte[2];
        BinaryPrimitives.WriteInt16BigEndian(countBytes, (short)columns.Count);
        ms.Write(countBytes);

        byte[] buf4 = new byte[4];
        byte[] buf2 = new byte[2];
        for (int i = 0; i < columns.Count; i++)
        {
            ColumnDef col = columns[i];
            byte[] nameBytes = Encoding.UTF8.GetBytes(col.Name);
            ms.Write(nameBytes);
            ms.WriteByte(0);

            BinaryPrimitives.WriteInt32BigEndian(buf4, 0);
            ms.Write(buf4);
            BinaryPrimitives.WriteInt16BigEndian(buf2, 0);
            ms.Write(buf2);
            BinaryPrimitives.WriteInt32BigEndian(buf4, col.TypeOid);
            ms.Write(buf4);
            BinaryPrimitives.WriteInt16BigEndian(buf2, col.TypeSize);
            ms.Write(buf2);
            BinaryPrimitives.WriteInt32BigEndian(buf4, -1);
            ms.Write(buf4);

            short fmt = formatCodes.Length == 1
                ? formatCodes[0]
                : (i < formatCodes.Length ? formatCodes[i] : (short)0);
            BinaryPrimitives.WriteInt16BigEndian(buf2, fmt);
            ms.Write(buf2);
        }

        await WriteSimpleFrameAsync(stream, 'T', ms.ToArray(), ct).ConfigureAwait(false);
    }

    private static async Task WriteDataRowAsync(NetworkStream stream, IReadOnlyList<ColumnDef> columns, object?[] row, short[] formatCodes, CancellationToken ct)
    {
        using MemoryStream ms = new();
        byte[] buf2 = new byte[2];
        byte[] buf4 = new byte[4];
        BinaryPrimitives.WriteInt16BigEndian(buf2, (short)row.Length);
        ms.Write(buf2);

        DateTimeOffset pgEpoch = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

        for (int i = 0; i < row.Length; i++)
        {
            object? value = row[i];
            if (value is null || value is DBNull)
            {
                BinaryPrimitives.WriteInt32BigEndian(buf4, -1);
                ms.Write(buf4);
                continue;
            }

            short fmt = formatCodes.Length == 1
                ? formatCodes[0]
                : (i < formatCodes.Length ? formatCodes[i] : (short)0);

            byte[] encoded;
            if (value is long l)
            {
                if (fmt == 1)
                {
                    encoded = new byte[8];
                    BinaryPrimitives.WriteInt64BigEndian(encoded, l);
                }
                else
                {
                    encoded = Encoding.UTF8.GetBytes(l.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            else if (value is DateTimeOffset dto)
            {
                if (fmt == 1)
                {
                    encoded = new byte[8];
                    long micros = (dto.ToUniversalTime() - pgEpoch).Ticks / 10L;
                    BinaryPrimitives.WriteInt64BigEndian(encoded, micros);
                }
                else
                {
                    encoded = Encoding.UTF8.GetBytes(dto.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss.ffffff+00", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            else
            {
                encoded = Encoding.UTF8.GetBytes(value.ToString() ?? string.Empty);
            }

            BinaryPrimitives.WriteInt32BigEndian(buf4, encoded.Length);
            ms.Write(buf4);
            ms.Write(encoded);
        }

        await WriteSimpleFrameAsync(stream, 'D', ms.ToArray(), ct).ConfigureAwait(false);
    }

    private static Task WriteAuthOkAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] payload = new byte[4];
        return WriteSimpleFrameAsync(stream, 'R', payload, ct);
    }

    private static Task WriteBackendKeyDataAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] payload = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(0, 4), 1);
        BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(4, 4), 2);
        return WriteSimpleFrameAsync(stream, 'K', payload, ct);
    }

    private static Task WriteParamStatusAsync(NetworkStream stream, string name, string value, CancellationToken ct)
    {
        byte[] nameBytes = Encoding.UTF8.GetBytes(name);
        byte[] valBytes = Encoding.UTF8.GetBytes(value);
        byte[] payload = new byte[nameBytes.Length + 1 + valBytes.Length + 1];
        Buffer.BlockCopy(nameBytes, 0, payload, 0, nameBytes.Length);
        Buffer.BlockCopy(valBytes, 0, payload, nameBytes.Length + 1, valBytes.Length);
        return WriteSimpleFrameAsync(stream, 'S', payload, ct);
    }

    private static Task WriteCommandCompleteAsync(NetworkStream stream, string tag, CancellationToken ct)
    {
        byte[] tagBytes = Encoding.UTF8.GetBytes(tag);
        byte[] payload = new byte[tagBytes.Length + 1];
        Buffer.BlockCopy(tagBytes, 0, payload, 0, tagBytes.Length);
        return WriteSimpleFrameAsync(stream, 'C', payload, ct);
    }

    private static Task WriteReadyForQueryAsync(NetworkStream stream, byte txStatus, CancellationToken ct)
        => WriteSimpleFrameAsync(stream, 'Z', [txStatus], ct);

    private static async Task WriteSimpleFrameAsync(NetworkStream stream, char type, byte[] payload, CancellationToken ct)
    {
        byte[] frame = new byte[5 + payload.Length];
        frame[0] = (byte)type;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), 4 + payload.Length);
        if (payload.Length > 0)
            Buffer.BlockCopy(payload, 0, frame, 5, payload.Length);

        await stream.WriteAsync(frame, ct).ConfigureAwait(false);
    }

    private static async Task<bool> ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), ct).ConfigureAwait(false);
            if (read == 0)
                return false;

            offset += read;
        }

        return true;
    }
}
