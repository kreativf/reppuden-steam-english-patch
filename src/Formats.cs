// Shared by the setup and the build tool: how the files are opened before they are compared, and how a .delta is applied.
//   raw   the file as it is
//   ls11  text archive (Koei LS11): the file + its unpacked blocks; packed again after patching
//   nb9   pictures: the file + the unpacked pictures; changed pictures are packed again after patching, the others are copied from the player's file
//   pdf   the manual: the file + its streams, decrypted with the empty password every PDF reader uses + the unpacked object streams (never packed again)
using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using System.Linq; using System.Security.Cryptography; using System.Text;
static class Formats {
    public static byte[] Open(string kind, byte[] f) { return kind == "pdf" ? Pdf(f) : kind == "ls11" ? All(f, Ls11(f)) : kind == "nb9" ? All(f, Nb9(f).Where(e => e.Packed).Select(e => e.Data)) : f; }
    public static byte[] Close(string kind, byte[] d) { return kind == "ls11" ? Ls11Pack(d) : kind == "nb9" ? Nb9Pack(d) : d; }
    static byte[] All(byte[] f, IEnumerable<byte[]> parts) { var o = new MemoryStream(); o.Write(f, 0, f.Length); foreach (var p in parts) o.Write(p, 0, p.Length); return o.ToArray(); }

    public static byte[] Apply(byte[] a, byte[] d, int size) {
        var o = new byte[size]; int p = 0, q = 0; long last = 0;
        while (q < size) { int n = (int)V(d, ref p); Buffer.BlockCopy(d, p, o, q, n); p += n; q += n; int m = (int)V(d, ref p); ulong z = V(d, ref p); long s = last + ((long)(z >> 1) ^ -(long)(z & 1)); if (m > 0) Buffer.BlockCopy(a, checked((int)s), o, q, m); q += m; last = s + m; }
        return o;
    }
    static ulong V(byte[] d, ref int p) { ulong v = 0; int s = 0; byte b; do { b = d[p++]; v |= (ulong)(b & 127) << s; s += 7; } while (b > 127); return v; }

    // ---- Koei bit code. Code of a value: n-1 ones, a zero, n bits of value-(2^n-2). Values below 256: a byte by its rank in the dictionary; above: copy from value-256 bytes back, then the length-3
    static int Len(int v) { int n = 1; while (v >= (1 << (n + 1)) - 2) n++; return n; }
    static byte[] Unpack(byte[] f, int at, int dic, int size) {
        long pos = (long)at * 8; var o = new byte[size]; int q = 0;
        Func<int> bit = () => { int b = f[pos >> 3] >> (7 - (int)(pos & 7)) & 1; pos++; return b; };
        Func<int> val = () => { int n = 1; while (bit() == 1) n++; int v = 0; for (int i = 0; i < n; i++) v = v << 1 | bit(); return (1 << n) - 2 + v; };
        while (q < size) { int s = val(); if (s < 256) o[q++] = f[dic + s]; else { int dist = s - 256, n = val() + 3; for (; n > 0; n--, q++) o[q] = o[q - dist]; } }
        return o;
    }
    static byte[] Dict(IEnumerable<byte[]> parts, int[] rank) { var c = new long[256]; foreach (var p in parts) foreach (var b in p) c[b]++; var d = Enumerable.Range(0, 256).OrderByDescending(b => c[b]).ThenBy(b => b).Select(b => (byte)b).ToArray(); for (int k = 0; k < 256; k++) rank[d[k]] = k; return d; }
    static byte[] Pack(byte[] x, int[] rank) {
        int N = x.Length, i = 0; var o = new MemoryStream(); int acc = 0, na = 0; Action<int, int> bits = (v, n) => { while (n-- > 0) { acc = acc << 1 | (v >> n & 1); if (++na == 8) { o.WriteByte((byte)acc); acc = 0; na = 0; } } };
        Action<int> put = v => { int n = Len(v); bits(((1 << (n - 1)) - 1) << 1, n); bits(v - ((1 << n) - 2), n); };
        var head = new Dictionary<int, int>(); var prev = new int[N]; Action<int> ins = p => { if (p + 3 <= N) { int k = x[p] << 16 | x[p + 1] << 8 | x[p + 2], h; prev[p] = head.TryGetValue(k, out h) ? h : -1; head[k] = p; } };
        while (i < N) {
            int bl = 0, bd = 0, c;
            if (i + 3 <= N && head.TryGetValue(x[i] << 16 | x[i + 1] << 8 | x[i + 2], out c)) for (int t = 0; c >= 0 && t < 64 && i - c <= 8191; t++, c = prev[c]) { int l = 3; while (i + l < N && l < 1000 && x[c + l] == x[i + l]) l++; if (l > bl) { bl = l; bd = i - c; } }
            bool copy = false; if (bl > 0) { int a = Len(bd + 256) + Len(bl - 3), b = 0; for (int k = 0; k < bl && b <= a; k++) b += Len(rank[x[i + k]]); copy = a < b; }
            if (copy) { put(bd + 256); put(bl - 3); for (int k = 0; k < bl; k++) ins(i + k); i += bl; } else { put(rank[x[i]]); ins(i); i++; }
        }
        if (na > 0) o.WriteByte((byte)(acc << (8 - na))); return o.ToArray();
    }
    static int Le(byte[] f, int p) { return BitConverter.ToInt32(f, p); }
    static int Be(byte[] f, int p) { return f[p] << 24 | f[p + 1] << 16 | f[p + 2] << 8 | f[p + 3]; }
    static void Wb(Stream o, int v) { o.Write(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }, 0, 4); }
    static void Wl(Stream o, int v) { o.Write(BitConverter.GetBytes(v), 0, 4); }
    static byte[] Cut(byte[] f, int p, int n) { var r = new byte[n]; Buffer.BlockCopy(f, p, r, 0, n); return r; }

    // ---- LS11: 16 bytes, dictionary, table (packed size, size, offset) up to a zero, data. Between: 16 bytes, count, count x (size, data)
    static List<byte[]> Ls11(byte[] f) { var L = new List<byte[]>(); for (int p = 272; Be(f, p) != 0; p += 12) { int c = Be(f, p), u = Be(f, p + 4), o = Be(f, p + 8); L.Add(c == u ? Cut(f, o, c) : Unpack(f, o, 16, u)); } return L; }
    static byte[] Ls11Pack(byte[] d) {
        var L = new List<byte[]>(); int p = 20; for (int n = Le(d, 16); n > 0; n--) { int l = Le(d, p); L.Add(Cut(d, p + 4, l)); p += 4 + l; } var rank = new int[256]; var dic = Dict(L, rank);
        var o = new MemoryStream(); var body = new MemoryStream(); o.Write(d, 0, 16); o.Write(dic, 0, 256); int off = 272 + 12 * L.Count + 4;
        foreach (var e in L) { var c = Pack(e, rank); if (c.Length >= e.Length) c = e; Wb(o, c.Length); Wb(o, e.Length); Wb(o, off); off += c.Length; body.Write(c, 0, c.Length); } Wb(o, 0); body.WriteTo(o); return o.ToArray();
    }
    // ---- NB9: count, count x 40 bytes (offset, size, width, height, packed, bits, 4 x 0), data; packed data = 'LWC' 1A, size, packed size, dictionary, bits. Between: count, count x (40 bytes, pack?, size, data)
    class Pic { public byte[] Head, Raw, Data; public bool Packed; }
    static List<Pic> Nb9(byte[] f) { int n = Le(f, 0), b = 4 + 40 * n; var L = new List<Pic>(); for (int i = 0; i < n; i++) { int h = 4 + 40 * i, o = b + Le(f, h), s = Le(f, h + 4); var e = new Pic { Head = Cut(f, h, 40), Raw = Cut(f, o, s), Packed = Le(f, h + 16) != 0 }; e.Data = e.Packed ? Unpack(f, o + 268, o + 12, Le(f, o + 4)) : e.Raw; L.Add(e); } return L; }
    static byte[] Nb9Pack(byte[] d) {
        int n = Le(d, 0), p = 4; var o = new MemoryStream(); var body = new MemoryStream(); Wl(o, n);
        for (; n > 0; n--) { var h = Cut(d, p, 40); bool pack = d[p + 40] == 1; int l = Le(d, p + 41); var x = Cut(d, p + 45, l); p += 45 + l;
            if (pack) { var rank = new int[256]; var dic = Dict(new[] { x }, rank); var c = Pack(x, rank); var m = new MemoryStream(); Wl(m, 0x1A43574C); Wl(m, l); Wl(m, c.Length); m.Write(dic, 0, 256); m.Write(c, 0, c.Length); x = m.ToArray(); }
            Buffer.BlockCopy(BitConverter.GetBytes((int)body.Length), 0, h, 0, 4); Buffer.BlockCopy(BitConverter.GetBytes(x.Length), 0, h, 4, 4); o.Write(h, 0, 40); body.Write(x, 0, x.Length); }
        body.WriteTo(o); return o.ToArray();
    }
    // build tool only: the English file in the shape that Close turns back into it
    public static byte[] Target(string kind, byte[] f, byte[] orig) {
        var o = new MemoryStream();
        if (kind == "ls11") { var L = Ls11(f); o.Write(f, 0, 16); Wl(o, L.Count); foreach (var e in L) { Wl(o, e.Length); o.Write(e, 0, e.Length); } return o.ToArray(); }
        if (kind == "nb9") { var A = Nb9(orig); var B = Nb9(f); Wl(o, B.Count); for (int i = 0; i < B.Count; i++) { var e = B[i]; bool pack = e.Packed && !e.Raw.SequenceEqual(A[i].Raw); Array.Clear(e.Head, 0, 8); o.Write(e.Head, 0, 40); o.WriteByte((byte)(pack ? 1 : 0)); var x = pack ? e.Data : e.Raw; Wl(o, x.Length); o.Write(x, 0, x.Length); } return o.ToArray(); }
        return f;
    }

    // ---- PDF 1.6, standard security handler V4/R4 (AES-128), empty user password
    static int Find(byte[] f, string s, int from, int to) { for (int i = from; i <= to - s.Length; i++) { int k = 0; while (k < s.Length && f[i + k] == s[k]) k++; if (k == s.Length) return i; } return -1; }
    static int Num(byte[] f, int p) { while (f[p] == ' ') p++; int v = 0; while (f[p] >= '0' && f[p] <= '9') v = v * 10 + f[p++] - '0'; return v; }
    static byte[] Key(byte[] f) {
        int e = Find(f, "/CFM/AESV2", 0, f.Length), o = Find(f, "/O(", e, f.Length) + 3, id = Find(f, "/ID[<", 0, f.Length) + 5; var m = new MemoryStream();
        m.Write(new byte[] { 0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08, 0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A }, 0, 32);
        for (int n = 0; n < 32; n++) { if (f[o] == '\\') { o++; byte c = f[o]; m.WriteByte(c == 'n' ? (byte)10 : c == 'r' ? (byte)13 : c == 't' ? (byte)9 : c == 'b' ? (byte)8 : c == 'f' ? (byte)12 : c); } else m.WriteByte(f[o]); o++; }
        m.Write(BitConverter.GetBytes(-Num(f, Find(f, "/P -", e, f.Length) + 4)), 0, 4); for (int n = 0; n < 16; n++) m.WriteByte(Convert.ToByte(Encoding.ASCII.GetString(f, id + 2 * n, 2), 16));
        using (var h = MD5.Create()) { var k = h.ComputeHash(m.ToArray()); for (int n = 0; n < 50; n++) k = h.ComputeHash(k); return k; }
    }
    static byte[] Pdf(byte[] f) {
        var key = Key(f); var o = new MemoryStream(); o.Write(f, 0, f.Length); int p = 0;
        using (var h = MD5.Create()) using (var aes = Aes.Create()) { aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
            while ((p = Find(f, " obj", p, f.Length)) >= 0) {
                int body = p + 4, q = p - 1; p = body; while (q > 0 && f[q] >= '0' && f[q] <= '9') q--; if (f[q] != ' ') continue; int gen = Num(f, q); q--; while (q > 0 && f[q] >= '0' && f[q] <= '9') q--; int num = Num(f, q + 1);
                int s = Find(f, "stream", body, Math.Min(f.Length, body + 4000)), e = Find(f, "endobj", body, Math.Min(f.Length, body + 4000)); if (s < 0 || (e >= 0 && e < s)) continue;
                int l = Find(f, "/Length ", body, s); if (l < 0) continue; int n = Num(f, l + 8), d = s + 6; if (f[d] == 13) d++; if (f[d] == 10) d++; if (d + n > f.Length || Find(f, "endstream", d + n, Math.Min(f.Length, d + n + 12)) < 0) continue; p = d + n;
                if (Find(f, "/XRef", body, s) >= 0 || n < 32 || n % 16 != 0) continue;
                var k = new byte[25]; Buffer.BlockCopy(key, 0, k, 0, 16); k[16] = (byte)num; k[17] = (byte)(num >> 8); k[18] = (byte)(num >> 16); k[19] = (byte)gen; k[20] = (byte)(gen >> 8); k[21] = 0x73; k[22] = 0x41; k[23] = 0x6C; k[24] = 0x54;
                var iv = new byte[16]; Buffer.BlockCopy(f, d, iv, 0, 16); byte[] c; try { using (var t = aes.CreateDecryptor(h.ComputeHash(k), iv)) c = t.TransformFinalBlock(f, d + 16, n - 16); } catch (CryptographicException) { continue; }
                o.Write(c, 0, c.Length);
                if (Find(f, "/ObjStm", body, s) >= 0) using (var z = new DeflateStream(new MemoryStream(c, 2, c.Length - 2), CompressionMode.Decompress)) z.CopyTo(o);
            } }
        return o.ToArray();
    }
}
