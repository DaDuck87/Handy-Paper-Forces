using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace MettleShopManager.Services;

/// <summary>
/// Password-protected backup files (.msmbackup): the usual backup zip, encrypted with AES-256-GCM in 1 MB
/// blocks. The key is made from the password (PBKDF2-SHA256); the salt is in the file, so the password
/// alone opens it on any PC. A changed, cut-off or reordered file is refused.
/// </summary>
public static class BackupCrypto
{
    public const string Extension = ".msmbackup";
    private static readonly byte[] Magic = "MSMBAK1\n"u8.ToArray();
    private const int SaltSize = 16, PrefixSize = 8, TagSize = 16, Block = 1 << 20;
    private const int HeaderSize = 8 + 4 + SaltSize + PrefixSize;

    /// <summary>A key with the salt and rounds it was made with. Text form: "{iterations}.{salt}.{key}".</summary>
    public sealed record Key(int Iterations, byte[] Salt, byte[] Secret)
    {
        public override string ToString() => $"{Iterations}.{Convert.ToBase64String(Salt)}.{Convert.ToBase64String(Secret)}";

        public static Key? Parse(string? text)
        {
            var p = (text ?? "").Split('.');
            if (p.Length != 3 || !int.TryParse(p[0], out var n)) return null;
            try
            {
                var k = new Key(n, Convert.FromBase64String(p[1]), Convert.FromBase64String(p[2]));
                return k.Salt.Length == SaltSize && k.Secret.Length == 32 ? k : null;
            }
            catch (FormatException) { return null; }
        }

        public static Key FromPassword(string password) =>
            Derive(password, AuthService.Iterations, RandomNumberGenerator.GetBytes(SaltSize));

        internal static Key Derive(string password, int iterations, byte[] salt) =>
            new(iterations, salt, Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32));
    }

    public static bool IsEncrypted(string path)
    {
        using var fs = File.OpenRead(path);
        var head = new byte[Magic.Length];
        return fs.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head.AsSpan().SequenceEqual(Magic);
    }

    /// <summary>A write-only stream that encrypts into <paramref name="target"/>. Dispose finishes the file.</summary>
    public static Stream Encrypt(Stream target, Key key) => new Writer(target, key);

    /// <summary>Decrypts to <paramref name="target"/> with the password, or with the program's saved key when it
    /// is the one the file was made with. Throws <see cref="BackupPasswordException"/> when neither fits.</summary>
    public static void Decrypt(string source, string target, Key? saved, string? password)
    {
        using var input = File.OpenRead(source);
        var header = new byte[HeaderSize];
        input.ReadExactly(header);
        if (!header.AsSpan(0, Magic.Length).SequenceEqual(Magic)) throw new InvalidDataException("That isn't a protected backup.");
        int iterations = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(8));
        if (iterations is < 1 or > 10_000_000) throw new InvalidDataException("The backup file is damaged.");
        var salt = header.AsSpan(12, SaltSize).ToArray();
        Key key;
        if (!string.IsNullOrEmpty(password)) key = Key.Derive(password, iterations, salt);
        else if (saved != null && saved.Iterations == iterations && saved.Salt.AsSpan().SequenceEqual(salt)) key = saved;
        else throw new BackupPasswordException("This backup is protected. Enter its backup password.");

        using var aes = new AesGcm(key.Secret, TagSize);
        using var output = File.Create(target);
        var frame = new byte[4 + TagSize];
        var data = new byte[Block];
        var plain = new byte[Block];
        for (uint n = 0; ; n++)
        {
            try
            {
                input.ReadExactly(frame);
                int word = BinaryPrimitives.ReadInt32LittleEndian(frame);
                bool last = word < 0;
                int size = word & int.MaxValue;
                if (size > Block) throw new InvalidDataException("The backup file is damaged.");
                input.ReadExactly(data, 0, size);
                aes.Decrypt(Nonce(header, n), data.AsSpan(0, size), frame.AsSpan(4), plain.AsSpan(0, size), Extra(header, last));
                output.Write(plain, 0, size);
                if (!last) continue;
                if (input.ReadByte() != -1) throw new InvalidDataException("The backup file is damaged.");
                return;
            }
            catch (AuthenticationTagMismatchException) when (n == 0)
            {
                throw new BackupPasswordException("That backup password isn't right (or the file is damaged).");
            }
            catch (Exception ex) when (ex is AuthenticationTagMismatchException or EndOfStreamException)
            {
                throw new InvalidDataException("The backup file is damaged or incomplete.");
            }
        }
    }

    private static byte[] Nonce(byte[] header, uint n)
    {
        var nonce = new byte[12];
        header.AsSpan(HeaderSize - PrefixSize, PrefixSize).CopyTo(nonce);
        BinaryPrimitives.WriteUInt32LittleEndian(nonce.AsSpan(PrefixSize), n);
        return nonce;
    }

    private static byte[] Extra(byte[] header, bool last)
    {
        var extra = new byte[HeaderSize + 1];
        header.CopyTo(extra, 0);
        extra[HeaderSize] = last ? (byte)1 : (byte)0;
        return extra;
    }

    private sealed class Writer : Stream
    {
        private readonly Stream _target;
        private readonly AesGcm _aes;
        private readonly byte[] _header = new byte[HeaderSize];
        private readonly byte[] _buffer = new byte[Block];
        private readonly byte[] _cipher = new byte[Block];
        private int _used;
        private uint _n;
        private bool _done;

        public Writer(Stream target, Key key)
        {
            _target = target;
            _aes = new AesGcm(key.Secret, TagSize);
            Magic.CopyTo(_header, 0);
            BinaryPrimitives.WriteInt32LittleEndian(_header.AsSpan(8), key.Iterations);
            key.Salt.CopyTo(_header, 12);
            RandomNumberGenerator.Fill(_header.AsSpan(HeaderSize - PrefixSize));
            _target.Write(_header);
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> data)
        {
            while (data.Length > 0)
            {
                if (_used == Block) Emit(last: false);
                int take = Math.Min(Block - _used, data.Length);
                data[..take].CopyTo(_buffer.AsSpan(_used));
                _used += take;
                data = data[take..];
            }
        }

        private void Emit(bool last)
        {
            var frame = new byte[4 + TagSize];
            BinaryPrimitives.WriteInt32LittleEndian(frame, last ? _used | int.MinValue : _used);
            _aes.Encrypt(Nonce(_header, _n++), _buffer.AsSpan(0, _used), _cipher.AsSpan(0, _used), frame.AsSpan(4), Extra(_header, last));
            _target.Write(frame);
            _target.Write(_cipher, 0, _used);
            _used = 0;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_done)
            {
                _done = true;
                Emit(last: true);
                _aes.Dispose();
                _target.Dispose();
            }
            base.Dispose(disposing);
        }

        public override void Flush() { }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}

/// <summary>A protected backup needs its password, or the one given was wrong.</summary>
public class BackupPasswordException : Exception
{
    public BackupPasswordException(string message) : base(message) { }
}
