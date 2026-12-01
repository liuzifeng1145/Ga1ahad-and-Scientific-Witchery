// NCM container decryptor.
// Derived from the Excαlibur project's NCM utility (MIT); kept as a small,
// auditable dev tool so the GASW site can rebuild its BGM from a local .ncm.
// usage: NcmDecrypt <in.ncm> <out.bin> [startOffset]
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

internal static class NcmDecrypt
{
    static readonly byte[] CoreKey = {
        0x68, 0x7A, 0x48, 0x52, 0x41, 0x6D, 0x73, 0x6F,
        0x35, 0x6B, 0x49, 0x6E, 0x62, 0x61, 0x78, 0x57,
    };

    static readonly int[] Bitrates = { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0 };
    static readonly int[] SampleRates = { 44100, 48000, 32000, 0 };

    static int Main(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: NcmDecrypt <in.ncm> <out.bin> [startOffset]"); return 2; }
        byte[] data = File.ReadAllBytes(args[0]);
        if (data.Length < 32 || Encoding.ASCII.GetString(data, 0, 8) != "CTENFDAM") return 3;

        int keyLen = BitConverter.ToInt32(data, 10);
        var encKey = new byte[keyLen];
        for (int i = 0; i < keyLen; i++) encKey[i] = (byte)(data[14 + i] ^ 0x64);

        byte[] plainKey;
        using (var aes = Aes.Create())
        {
            aes.Key = CoreKey; aes.Mode = CipherMode.ECB; aes.Padding = PaddingMode.PKCS7;
            using (var dec = aes.CreateDecryptor()) plainKey = dec.TransformFinalBlock(encKey, 0, encKey.Length);
        }
        Console.WriteLine("plainKey=" + Encoding.ASCII.GetString(plainKey, 0, Math.Min(32, plainKey.Length)).Replace("\0", "."));
        var rc4Key = new byte[plainKey.Length - 17];
        Array.Copy(plainKey, 17, rc4Key, 0, rc4Key.Length);   // strip "neteasecloudmusic"
        byte[] box = BuildKeyBox(rc4Key);

        int baseOffset = 14 + keyLen;
        int metaLen = BitConverter.ToInt32(data, baseOffset);
        int metaEnd = baseOffset + 4 + metaLen;

        int forced = args.Length > 2 ? int.Parse(args[2]) : -1;
        int audioStart = forced;
        if (audioStart < 0)
        {
            int imageLen = BitConverter.ToInt32(data, metaEnd + 9);
            int fromImage = metaEnd + 13 + imageLen;
            if (imageLen > 0 && fromImage < data.Length - 4096 && LooksLikeMp3(data, fromImage, box)) audioStart = fromImage;
            else audioStart = FindAudioStart(data, metaEnd, box);
        }
        if (audioStart < 0) { Console.Error.WriteLine("audio start not found (metaEnd=" + metaEnd + ")"); return 4; }

        int audioLen = data.Length - audioStart;
        var audio = new byte[audioLen];
        Buffer.BlockCopy(data, audioStart, audio, 0, audioLen);
        for (int i = 0; i < audioLen; i++)
        {
            int j = (i + 1) & 0xff;
            audio[i] ^= box[(box[j] + box[(box[j] + j) & 0xff]) & 0xff];
        }
        File.WriteAllBytes(args[1], audio);
        Console.WriteLine("audioStart=" + audioStart + " bytes=" + audioLen + " first=" +
            audio[0].ToString("X2") + audio[1].ToString("X2") + audio[2].ToString("X2") + audio[3].ToString("X2"));
        return 0;
    }

    static int FindAudioStart(byte[] data, int from, byte[] box)
    {
        int limit = Math.Min(data.Length - 4096, from + 2 * 1024 * 1024);
        for (int start = from; start <= limit; start++)
        {
            byte b0 = Xor(data[start], box, 0);
            byte b1 = Xor(data[start + 1], box, 1);
            byte b2 = Xor(data[start + 2], box, 2);
            byte b3 = Xor(data[start + 3], box, 3);
            if (b0 == 0x66 && b1 == 0x4C && b2 == 0x61 && b3 == 0x43) return start;   // fLaC
            if (b0 == 0x4F && b1 == 0x67 && b2 == 0x67 && b3 == 0x53) return start;   // OggS
            if (b0 == 0x52 && b1 == 0x49 && b2 == 0x46 && b3 == 0x46) return start;   // RIFF
            if (b0 == 0x00 && b1 == 0x00 && b2 == 0x00 && b3 == 0x66) return start;   // mp4 ftyp box
            if (b0 == 0x49 && b1 == 0x44 && b2 == 0x33) return start;                 // ID3
            if (b0 == 0xFF && (b1 & 0xE0) == 0xE0 && LooksLikeMp3(data, start, box)) return start;
        }
        return -1;
    }

    /// <summary>Three consecutive, well-formed MPEG audio frames = the real audio start.</summary>
    static bool LooksLikeMp3(byte[] data, int start, byte[] box)
    {
        int offset = start;
        for (int frame = 0; frame < 3; frame++)
        {
            if (offset + 4 > data.Length) return false;
            byte h0 = Xor(data[offset], box, offset - start);
            byte h1 = Xor(data[offset + 1], box, offset - start + 1);
            byte h2 = Xor(data[offset + 2], box, offset - start + 2);
            if (h0 != 0xFF || (h1 & 0xE0) != 0xE0) return false;

            int version = (h1 >> 3) & 0x03;      // 3 = MPEG1
            int layer = (h1 >> 1) & 0x03;        // 1 = Layer III
            int bitrateIndex = (h2 >> 4) & 0x0F;
            int sampleIndex = (h2 >> 2) & 0x03;
            if (version != 3 || layer != 1 || bitrateIndex == 0 || bitrateIndex == 15 || sampleIndex == 3) return false;

            int bitrate = Bitrates[bitrateIndex] * 1000;
            int sampleRate = SampleRates[sampleIndex];
            int padding = (h2 >> 1) & 0x01;
            int frameLen = 144 * bitrate / sampleRate + padding;
            if (frameLen < 24) return false;
            offset += frameLen;
        }
        return true;
    }

    static byte Xor(byte value, byte[] box, int i)
    {
        int j = (i + 1) & 0xff;
        return (byte)(value ^ box[(box[j] + box[(box[j] + j) & 0xff]) & 0xff]);
    }

    static byte[] BuildKeyBox(byte[] key)
    {
        var box = new byte[256];
        for (int i = 0; i < 256; i++) box[i] = (byte)i;
        byte last = 0;
        for (int i = 0; i < 256; i++)
        {
            last = (byte)(box[i] + last + key[i % key.Length]);
            byte t = box[i]; box[i] = box[last]; box[last] = t;
        }
        return box;
    }
}
