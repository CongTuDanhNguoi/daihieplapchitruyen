// Va cot VI cua LocData trong config_assets_all.bundle theo UName (ma chuoi), khong phu thuoc ban game.
// UnityFS (LZ4) -> SerializedFile v22 -> MonoBehaviour "LocData" -> Odin. Ban Python tuong ung: tools/vao.py, tools/odin.py.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

static class Patcher
{
    // Doc ban dich nhung san (vi.bin.gz): UName\0VI\0 UName\0VI\0 ... (UTF-8, VI da doi \n thanh xuong dong that)
    public static Dictionary<string, string> LoadVi()
    {
        byte[] raw;
        using (var z = new GZipStream(Core.Res("vi.bin.gz"), CompressionMode.Decompress))
        using (var ms = new MemoryStream()) { z.CopyTo(ms); raw = ms.ToArray(); }
        var parts = Encoding.UTF8.GetString(raw).Split('\0');
        var d = new Dictionary<string, string>(parts.Length / 2);
        for (int i = 0; i + 1 < parts.Length; i += 2) d[parts[i]] = parts[i + 1];
        return d;
    }

    public sealed class Img { public int W, H; public byte[] Px; }

    // Anh da lat doc (Unity luu hang duoi truoc), RGBA32: ten\0 w(4) h(4) pixel ... (anh.bin.gz, tools/dong_goi_anh.py)
    public static Dictionary<string, Img> LoadImgs()
    {
        var d = new Dictionary<string, Img>();
        var rs = Core.Res("anh.bin.gz");
        if (rs == null) return d;
        byte[] b;
        using (var z = new GZipStream(rs, CompressionMode.Decompress))
        using (var ms = new MemoryStream()) { z.CopyTo(ms); b = ms.ToArray(); }
        int p = 0;
        while (p < b.Length)
        {
            int e = p; while (b[e] != 0) e++;
            string n = Encoding.UTF8.GetString(b, p, e - p); p = e + 1;
            int w = LE32(b, p), h = LE32(b, p + 4); p += 8;
            d[n] = new Img { W = w, H = h, Px = Sub(b, p, w * h * 4) }; p += w * h * 4;
        }
        return d;
    }

    // Tra ve so dong da va
    public static int Build(string src, string dst, Dictionary<string, string> vi)
    {
        int hit = 0;
        Rewrite(src, dst, sf => { int x = 0; byte[] r = PatchSerialized(sf, vi, ref x); hit += x; return r; });
        if (hit == 0) { File.Delete(dst); throw new UserError("Không thấy bảng chữ LocData trong file này, nên không vá được."); }
        return hit;
    }

    // Thay diem anh cua cac Texture2D theo ten. File anh giai nen ra ~1,6 GB nen khong nap het: chi giai nen, sua, nen lai cac khoi LZ4
    // chua anh; khoi con lai giu nguyen tung byte. Kich thuoc object khong doi nen offset node/object khong doi. Tra ve so texture da va;
    // 0 (khong ghi dst) neu file khong co texture khop.
    public static int BuildTex(string src, string dst, Dictionary<string, Img> imgs)
    {
        byte[] f = File.ReadAllBytes(src);
        bool gz = f.Length > 2 && f[0] == 0x1f && f[1] == 0x8b;
        if (gz)
            using (var z = new GZipStream(new MemoryStream(f), CompressionMode.Decompress))
            using (var ms = new MemoryStream(f.Length * 2)) { z.CopyTo(ms); f = ms.ToArray(); }
        if (f.Length < 64 || Encoding.ASCII.GetString(f, 0, 7) != "UnityFS") return 0;
        int p = 8;
        uint ver = BE32(f, p); p += 4;
        int hs = p;
        while (f[p++] != 0) { }
        while (f[p++] != 0) { }
        byte[] hdrStr = Sub(f, hs, p - hs);
        p += 8;
        int cs = (int)BE32(f, p), us = (int)BE32(f, p + 4); uint flags = BE32(f, p + 8); p += 12;
        if (ver >= 7) p = (p + 15) & ~15;
        bool tail = (flags & 0x80) != 0;
        byte[] info = Unpack((int)(flags & 0x3F), f, tail ? f.Length - cs : p, cs, us);
        int dataPos = tail ? p : p + cs;

        byte[] hash = Sub(info, 0, 16);
        int nb = (int)BE32(info, 16), q = 20;
        var bu = new int[nb]; var bc = new int[nb]; var bf = new int[nb];
        var ustart = new long[nb + 1]; var cstart = new long[nb];
        long cp = dataPos;
        for (int i = 0; i < nb; i++)
        {
            bu[i] = (int)BE32(info, q); bc[i] = (int)BE32(info, q + 4); bf[i] = (info[q + 8] << 8) | info[q + 9]; q += 10;
            ustart[i + 1] = ustart[i] + bu[i]; cstart[i] = cp; cp += bc[i];
        }
        int nodesAt = q;
        int nn = (int)BE32(info, q); q += 4;
        var no = new long[nn]; var ns = new long[nn]; var nf = new uint[nn]; var np = new string[nn];
        for (int i = 0; i < nn; i++)
        {
            no[i] = BE64(info, q); ns[i] = BE64(info, q + 8); nf[i] = BE32(info, q + 16); q += 20;
            int e0 = q; while (info[q] != 0) q++;
            np[i] = Encoding.UTF8.GetString(info, e0, q - e0); q++;
        }

        var dirty = new SortedDictionary<int, byte[]>();
        Func<long, int> blockOf = off => { int lo = 0, hi = nb - 1; while (lo < hi) { int m = (lo + hi + 1) / 2; if (ustart[m] <= off) lo = m; else hi = m - 1; } return lo; };
        Func<int, byte[]> dec = b => { byte[] d; return dirty.TryGetValue(b, out d) ? d : Unpack(bf[b] & 0x3F, f, (int)cstart[b], bc[b], bu[b]); };
        Func<long, int, byte[]> read = (off, len) =>
        {
            var r = new byte[len];
            for (int got = 0; got < len; )
            {
                int b = blockOf(off + got); byte[] d = dec(b);
                int at = (int)(off + got - ustart[b]), n = Math.Min(len - got, bu[b] - at);
                Buffer.BlockCopy(d, at, r, got, n); got += n;
            }
            return r;
        };
        Action<long, byte[]> write = (off, src2) =>
        {
            for (int done = 0; done < src2.Length; )
            {
                int b = blockOf(off + done);
                byte[] d = dirty.ContainsKey(b) ? dirty[b] : Unpack(bf[b] & 0x3F, f, (int)cstart[b], bc[b], bu[b]);
                int at = (int)(off + done - ustart[b]), n = Math.Min(src2.Length - done, bu[b] - at);
                Buffer.BlockCopy(src2, done, d, at, n); done += n;
                dirty[b] = d;
            }
        };

        int hit = 0;
        for (int k = 0; k < nn; k++)
        {
            if ((nf[k] & 4) == 0) continue;
            byte[] h0 = read(no[k], 64);
            if (BE32(h0, 8) != 22 || h0[16] != 0) continue;
            long dataOff = BE64(h0, 32);
            if (dataOff < 64 || dataOff > 256L * 1024 * 1024) continue;
            byte[] head = read(no[k], (int)dataOff);
            int[] cls; int oc, tab;
            int tc = ParseTab(head, out cls, out oc, out tab, out dataOff);
            for (int i = 0; i < oc; i++)
            {
                int e = tab + 24 * i, ti = LE32(head, e + 20);
                if (ti < 0 || ti >= tc || cls[ti] != 28) continue;
                long a = no[k] + dataOff + LE64(head, e + 8); int sz = LE32(head, e + 16);
                if (sz < 64) continue;
                byte[] obj = read(a, sz);
                int nl = LE32(obj, 0);
                if (nl < 1 || nl > 64) continue;
                Img im;
                if (!imgs.TryGetValue(Encoding.ASCII.GetString(obj, 4, nl), out im)) continue;
                int ne = 4 + ((nl + 3) & ~3), px = im.Px.Length;
                // sau ten: fallback format(4) + 2 bool (canh 4) roi width, height, completeImageSize
                if (LE32(obj, ne + 8) != im.W || LE32(obj, ne + 12) != im.H || LE32(obj, ne + 16) != px) continue;
                for (int z = ne + 20; z + 4 <= sz; z++)
                {
                    if (LE32(obj, z) != px) continue;
                    // anh nhung trong object: [do dai][diem anh][StreamData rong]
                    if (z + 4 + px <= sz && sz - (z + 4 + px) <= 64) { write(a + z + 4, im.Px); hit++; break; }
                    // anh nam trong file .resS cung bundle: [do dai = 0][StreamData: offset(8) size(4) duong dan(chuoi)]
                    if (z < 12 || LE32(obj, z - 12) != 0 || z + 8 > sz) continue;
                    int pl = LE32(obj, z + 4);
                    if (pl < 1 || pl > 260 || z + 8 + pl > sz) continue;
                    string path = Encoding.UTF8.GetString(obj, z + 8, pl);
                    long off = LE64(obj, z - 8); int rn = -1;
                    for (int m = 0; m < nn; m++) if (np[m].Length > 0 && path.EndsWith(np[m], StringComparison.Ordinal)) { rn = m; break; }
                    if (rn < 0 || off < 0 || off + px > ns[rn]) continue;
                    write(no[rn] + off, im.Px); hit++; break;
                }
            }
        }
        if (hit == 0) return 0;

        var enc = new Dictionary<int, byte[]>(); var ht = new int[1 << 14];
        foreach (var kv in dirty)
        {
            var t = new byte[bu[kv.Key] + bu[kv.Key] / 255 + 64];
            int cl = Lz4Enc(kv.Value, 0, bu[kv.Key], t, ht);
            bool c = cl < bu[kv.Key];
            enc[kv.Key] = c ? Sub(t, 0, cl) : kv.Value;
            bc[kv.Key] = enc[kv.Key].Length; bf[kv.Key] = (bf[kv.Key] & ~0x3F) | (c ? 3 : 0);
        }
        var inf = new MemoryStream();
        inf.Write(hash, 0, 16); W32(inf, nb);
        long csum = 0;
        for (int i = 0; i < nb; i++) { W32(inf, bu[i]); W32(inf, bc[i]); inf.WriteByte((byte)(bf[i] >> 8)); inf.WriteByte((byte)bf[i]); csum += bc[i]; }
        inf.Write(info, nodesAt, info.Length - nodesAt);
        byte[] ib = inf.ToArray();
        var ic = new byte[ib.Length + ib.Length / 255 + 64];
        int icl = Lz4Enc(ib, 0, ib.Length, ic, ht);

        using (var raw = new FileStream(dst, FileMode.Create, FileAccess.Write))
        using (Stream o = gz ? (Stream)new GZipStream(raw, CompressionMode.Compress) : raw)
        {
            var h = new MemoryStream();
            h.Write(Encoding.ASCII.GetBytes("UnityFS\0"), 0, 8); W32(h, (int)ver); h.Write(hdrStr, 0, hdrStr.Length);
            int hdrEnd = (int)h.Length + 8 + 12;
            int infoAt = ver >= 7 ? (hdrEnd + 15) & ~15 : hdrEnd;
            W64(h, (long)infoAt + icl + csum); W32(h, icl); W32(h, ib.Length); W32(h, (int)(flags & ~0x80u));
            while (h.Length < infoAt) h.WriteByte(0);
            h.WriteTo(o);
            o.Write(ic, 0, icl);
            for (int i = 0; i < nb; i++)
            {
                byte[] d; if (enc.TryGetValue(i, out d)) o.Write(d, 0, d.Length); else o.Write(f, (int)cstart[i], bc[i]);
            }
        }
        return hit;
    }

    // Doc UnityFS (co the boc gzip), cho moi node SerializedFile goi patch, ghi lai UnityFS (LZ4, bang thong tin o dau file; boc gzip neu nguon boc gzip)
    static void Rewrite(string src, string dst, Func<byte[], byte[]> patch)
    {
        byte[] f = File.ReadAllBytes(src);
        bool gz = f.Length > 2 && f[0] == 0x1f && f[1] == 0x8b;
        if (gz)
            using (var z = new GZipStream(new MemoryStream(f), CompressionMode.Decompress))
            using (var ms = new MemoryStream(f.Length * 2)) { z.CopyTo(ms); f = ms.ToArray(); }
        if (f.Length < 64 || Encoding.ASCII.GetString(f, 0, 7) != "UnityFS") throw new UserError("File chữ của game không đúng định dạng Unity bundle.");
        int p = 8;
        uint ver = BE32(f, p); p += 4;
        int hs = p;
        while (f[p++] != 0) { }
        while (f[p++] != 0) { }
        byte[] hdrStr = Sub(f, hs, p - hs);
        long total = BE64(f, p); p += 8;
        int cs = (int)BE32(f, p), us = (int)BE32(f, p + 4); uint flags = BE32(f, p + 8); p += 12;
        if (ver >= 7) p = (p + 15) & ~15;
        // Co 0x80: bang thong tin nam cuoi file (UnityPy va vai cong cu khac luu kieu nay); ban ra luon dat bang o dau file.
        bool tail = (flags & 0x80) != 0;
        byte[] info = Unpack((int)(flags & 0x3F), f, tail ? f.Length - cs : p, cs, us);
        int dataPos = tail ? p : p + cs;

        int q = 0;
        byte[] hash = Sub(info, 0, 16); q = 16;
        int nb = (int)BE32(info, q); q += 4;
        var bu = new int[nb]; var bc = new int[nb]; var bf = new int[nb];
        long sum = 0;
        for (int i = 0; i < nb; i++) { bu[i] = (int)BE32(info, q); bc[i] = (int)BE32(info, q + 4); bf[i] = (info[q + 8] << 8) | info[q + 9]; q += 10; sum += bu[i]; }
        int nn = (int)BE32(info, q); q += 4;
        var no = new long[nn]; var ns = new long[nn]; var nf = new uint[nn]; var np = new string[nn];
        for (int i = 0; i < nn; i++)
        {
            no[i] = BE64(info, q); ns[i] = BE64(info, q + 8); nf[i] = BE32(info, q + 16); q += 20;
            int e = q; while (info[e] != 0) e++;
            np[i] = Encoding.UTF8.GetString(info, q, e - q); q = e + 1;
        }
        if (sum > 1500000000L) throw new UserError("Bundle quá lớn để vá trong bộ nhớ.");

        var data = new byte[sum];
        long dp = 0, cp = dataPos;
        for (int i = 0; i < nb; i++)
        {
            byte[] one = Unpack(bf[i] & 0x3F, f, (int)cp, bc[i], bu[i]);
            Buffer.BlockCopy(one, 0, data, (int)dp, bu[i]); dp += bu[i]; cp += bc[i];
        }
        f = null;

        var outData = new MemoryStream((int)sum + (1 << 20));
        for (int i = 0; i < nn; i++)
        {
            byte[] node = Sub(data, (int)no[i], (int)ns[i]);
            if ((nf[i] & 4) != 0) node = patch(node);
            no[i] = outData.Length; ns[i] = node.Length;
            outData.Write(node, 0, node.Length);
        }
        data = null;

        // Nen lai tung khoi 128KB bang LZ4
        byte[] nd = outData.GetBuffer(); int ndLen = (int)outData.Length;
        int cnt = (ndLen + 0x1FFFF) / 0x20000;
        var blocks = new MemoryStream(ndLen / 2);
        var binfo = new MemoryStream();
        var ht = new int[1 << 14]; var tmp = new byte[0x20000 + 0x20000 / 255 + 64];
        for (int i = 0; i < cnt; i++)
        {
            int off = i * 0x20000, n = Math.Min(0x20000, ndLen - off);
            int cl = Lz4Enc(nd, off, n, tmp, ht);
            bool c = cl < n;
            blocks.Write(c ? tmp : Sub(nd, off, n), 0, c ? cl : n);
            W32(binfo, n); W32(binfo, c ? cl : n); binfo.WriteByte(0); binfo.WriteByte(c ? (byte)3 : (byte)0);
        }
        var inf = new MemoryStream();
        inf.Write(hash, 0, 16); W32(inf, cnt);
        byte[] bi = binfo.ToArray(); inf.Write(bi, 0, bi.Length);
        W32(inf, nn);
        for (int i = 0; i < nn; i++)
        {
            W64(inf, no[i]); W64(inf, ns[i]); W32(inf, (int)nf[i]);
            byte[] s = Encoding.UTF8.GetBytes(np[i]); inf.Write(s, 0, s.Length); inf.WriteByte(0);
        }
        byte[] ib = inf.ToArray();
        var ic = new byte[ib.Length + ib.Length / 255 + 64];
        int icl = Lz4Enc(ib, 0, ib.Length, ic, ht);

        using (var raw = new FileStream(dst, FileMode.Create, FileAccess.Write))
        using (Stream o = gz ? (Stream)new GZipStream(raw, CompressionMode.Compress) : raw)
        {
            var h = new MemoryStream();
            h.Write(Encoding.ASCII.GetBytes("UnityFS\0"), 0, 8); W32(h, (int)ver); h.Write(hdrStr, 0, hdrStr.Length);
            int hdrEnd = (int)h.Length + 8 + 12;
            int infoAt = ver >= 7 ? (hdrEnd + 15) & ~15 : hdrEnd;
            W64(h, (long)infoAt + icl + blocks.Length); W32(h, icl); W32(h, ib.Length); W32(h, (int)(flags & ~0x80u));
            while (h.Length < infoAt) h.WriteByte(0);
            h.WriteTo(o);
            o.Write(ic, 0, icl);
            blocks.WriteTo(o);
        }
    }

    // ---- SerializedFile v22 ----
    // Bang kieu + bang object cua SerializedFile v22. Tra ve so kieu; tab = vi tri bang object (moi muc 24 byte)
    static int ParseTab(byte[] sf, out int[] cls, out int oc, out int tab, out long dataOff)
    {
        dataOff = BE64(sf, 32);
        int p = 48;
        while (sf[p++] != 0) { }
        p += 4;
        bool tt = sf[p++] != 0;
        int tc = LE32(sf, p); p += 4;
        cls = new int[tc];
        for (int i = 0; i < tc; i++)
        {
            cls[i] = LE32(sf, p); p += 3 + 4;  // classID, isStripped, scriptTypeIndex
            if (cls[i] == 114) p += 16;
            p += 16;
            if (tt)
            {
                int nodes = LE32(sf, p), sb = LE32(sf, p + 4); p += 8 + nodes * 32 + sb;
                p += 4 + 4 * LE32(sf, p);
            }
        }
        oc = LE32(sf, p); p += 4;
        p = (p + 3) & ~3;
        tab = p;
        if (oc < 0 || tab + 24L * oc > dataOff) throw new UserError("Không đọc được bảng object của bundle.");
        return tc;
    }

    static byte[] PatchSerialized(byte[] sf, Dictionary<string, string> vi, ref int hit)
    {
        if (sf.Length < 64) return sf;
        uint ver = BE32(sf, 8);
        if (ver != 22) throw new UserError("Bản game này dùng định dạng dữ liệu Unity khác (SerializedFile " + ver + "), bộ cài chưa hỗ trợ.");
        if (sf[16] != 0) throw new UserError("Dữ liệu Unity kiểu big-endian, bộ cài chưa hỗ trợ.");
        int[] cls; int oc, tab; long dataOff;
        int tc = ParseTab(sf, out cls, out oc, out tab, out dataOff);

        int loc = -1; int absLoc = 0, sizeLoc = 0; long bsLoc = 0;
        for (int i = 0; i < oc; i++)
        {
            int e = tab + 24 * i;
            int ti = LE32(sf, e + 20);
            if (ti < 0 || ti >= tc) throw new UserError("Bảng object của bundle không hợp lệ.");
            if (cls[ti] != 114) continue;
            long bs = LE64(sf, e + 8); int sz = LE32(sf, e + 16); long a = dataOff + bs;
            if (sz < 100 || a + sz > sf.Length) continue;
            if (LE32(sf, (int)a + 28) == 7 && Encoding.ASCII.GetString(sf, (int)a + 32, 7) == "LocData" && sz > sizeLoc) { loc = i; absLoc = (int)a; sizeLoc = sz; bsLoc = bs; }
        }
        if (loc < 0) return sf;

        int cntPos = absLoc + 40 + 4;  // m_Name "LocData" (4+8) sau 28 byte dau, roi SerializedFormat (4), roi SerializedBytes
        int cnt = LE32(sf, cntPos);
        int oldPad = ((cnt + 3) & ~3) - cnt;
        if (cnt < 0 || cntPos + 4 + cnt + oldPad > absLoc + sizeLoc || sf[cntPos + 4] != 1) throw new UserError("Cấu trúc LocData không như dự kiến.");
        byte[] nb = OdinPatch(sf, cntPos + 4, cnt, vi, ref hit);

        var obj = new MemoryStream(sizeLoc + (nb.Length - cnt) + 16);
        obj.Write(sf, absLoc, cntPos - absLoc);
        W32le(obj, nb.Length); obj.Write(nb, 0, nb.Length);
        for (int i = 0; i < ((nb.Length + 3) & ~3) - nb.Length; i++) obj.WriteByte(0);
        int sufAt = cntPos + 4 + cnt + oldPad;
        obj.Write(sf, sufAt, absLoc + sizeLoc - sufAt);
        int newSize = (int)obj.Length;
        int pad = (int)(((8 - ((long)newSize - sizeLoc) % 8) + 8) % 8);
        for (int i = 0; i < pad; i++) obj.WriteByte(0);
        long shift = obj.Length - sizeLoc;

        var res = new MemoryStream(sf.Length + (int)shift);
        byte[] head = Sub(sf, 0, (int)dataOff);
        for (int i = 0; i < oc; i++)
        {
            int e = tab + 24 * i;
            if (i == loc) { PutLE32(head, e + 16, newSize); continue; }
            long bs = LE64(sf, e + 8);
            if (bs > bsLoc) PutLE64(head, e + 8, bs + shift);
        }
        PutBE64(head, 24, sf.Length + shift);
        res.Write(head, 0, head.Length);
        res.Write(sf, (int)dataOff, absLoc - (int)dataOff);
        obj.WriteTo(res);
        res.Write(sf, absLoc + sizeLoc, sf.Length - absLoc - sizeLoc);
        return res.ToArray();
    }

    // ---- Odin: duyet cac ban ghi, thay chuoi VI theo UName ----
    static byte[] OdinPatch(byte[] b, int start, int len, Dictionary<string, string> vi, ref int hit)
    {
        int p = start, end = start + len;
        var o = new MemoryStream(len + (len >> 3));
        int last = p;
        if (b[p++] != 1) throw new UserError("Odin: đầu bảng lạ.");
        Str(b, ref p); TypeEntry(b, ref p); p += 4;
        if (b[p++] != 6) throw new UserError("Odin: không thấy mảng bản ghi.");
        long n = LE64(b, p); p += 8;
        for (long r = 0; r < n; r++)
        {
            if (b[p++] != 2) throw new UserError("Odin: bản ghi lạ.");
            TypeEntry(b, ref p); p += 4;
            string uname = null; int v0 = -1, v1 = -1;
            while (true)
            {
                int t = b[p++];
                if (t == 5) break;
                string name = Str(b, ref p);
                if (t == 39)
                {
                    int s0 = p; string val = Str(b, ref p);
                    if (name == "UName") uname = val; else if (name == "VI") { v0 = s0; v1 = p; }
                }
                else if (t == 23) p += 4;
                else if (t == 27) p += 8;
                else if (t == 43) p += 1;
                else if (t != 45) throw new UserError("Odin: kiểu trường lạ " + t);
            }
            string nv;
            if (uname != null && v0 >= 0 && vi.TryGetValue(uname, out nv))
            {
                o.Write(b, last, v0 - last);
                byte[] raw = Encoding.Unicode.GetBytes(nv);
                o.WriteByte(1); W32le(o, raw.Length / 2); o.Write(raw, 0, raw.Length);
                last = v1; hit++;
            }
        }
        if (b[p] != 7 || b[p + 1] != 5 || p + 2 > end) throw new UserError("Odin: cuối bảng lạ.");
        o.Write(b, last, end - last);
        return o.ToArray();
    }

    static string Str(byte[] b, ref int p)
    {
        int flag = b[p++]; int n = LE32(b, p); p += 4;
        string s;
        if (flag == 0) { s = Encoding.GetEncoding(28591).GetString(b, p, n); p += n; }
        else { s = Encoding.Unicode.GetString(b, p, 2 * n); p += 2 * n; }
        return s;
    }

    static void TypeEntry(byte[] b, ref int p)
    {
        int t = b[p++];
        if (t == 47) { p += 4; Str(b, ref p); }
        else if (t == 48) p += 4;
        else if (t != 46) throw new UserError("Odin: type entry lạ " + t);
    }

    // ---- nen/giai nen ----
    static byte[] Unpack(int comp, byte[] s, int sp, int sl, int ul)
    {
        var d = new byte[ul];
        if (comp == 0) Buffer.BlockCopy(s, sp, d, 0, ul);
        else if (comp == 2 || comp == 3) Lz4Dec(s, sp, sl, d, ul);
        else throw new UserError("Bundle nén kiểu LZMA, bộ cài chưa hỗ trợ.");
        return d;
    }

    static void Lz4Dec(byte[] s, int sp, int sl, byte[] d, int dl)
    {
        int se = sp + sl, dp = 0;
        while (sp < se)
        {
            int tok = s[sp++], ll = tok >> 4, b;
            if (ll == 15) do { b = s[sp++]; ll += b; } while (b == 255);
            Buffer.BlockCopy(s, sp, d, dp, ll); sp += ll; dp += ll;
            if (sp >= se) break;
            int m = dp - (s[sp] | (s[sp + 1] << 8)); sp += 2;
            int ml = tok & 15;
            if (ml == 15) do { b = s[sp++]; ml += b; } while (b == 255);
            ml += 4;
            while (ml-- > 0) d[dp++] = d[m++];
        }
        if (dp != dl) throw new UserError("Giải nén LZ4 sai kích thước.");
    }

    // LZ4 tham lam, 1 bang bam. Tuan thu rang buoc cua khoi LZ4: 5 byte cuoi la literal, match cuoi bat dau cach cuoi >= 12.
    static int Lz4Enc(byte[] s, int so, int n, byte[] d, int[] ht)
    {
        Array.Clear(ht, 0, ht.Length);
        int dp = 0, anchor = 0, ip = 0, limit = n - 12;
        while (ip < limit)
        {
            uint v = BitConverter.ToUInt32(s, so + ip);
            int h = (int)((v * 2654435761u) >> 18);
            int r = ht[h] - 1; ht[h] = ip + 1;
            if (r < 0 || ip - r > 65535 || BitConverter.ToUInt32(s, so + r) != v) { ip++; continue; }
            int ml = 4;
            while (ip + ml < n - 5 && s[so + r + ml] == s[so + ip + ml]) ml++;
            int lit = ip - anchor;
            int tp = dp++;
            d[tp] = (byte)((lit >= 15 ? 15 : lit) << 4);
            if (lit >= 15) dp = Ext(d, dp, lit - 15);
            Buffer.BlockCopy(s, so + anchor, d, dp, lit); dp += lit;
            d[dp++] = (byte)(ip - r); d[dp++] = (byte)((ip - r) >> 8);
            int m4 = ml - 4;
            d[tp] |= (byte)(m4 >= 15 ? 15 : m4);
            if (m4 >= 15) dp = Ext(d, dp, m4 - 15);
            ip += ml; anchor = ip;
        }
        int ll = n - anchor;
        d[dp++] = (byte)((ll >= 15 ? 15 : ll) << 4);
        if (ll >= 15) dp = Ext(d, dp, ll - 15);
        Buffer.BlockCopy(s, so + anchor, d, dp, ll);
        return dp + ll;
    }

    static int Ext(byte[] d, int dp, int v)
    {
        while (v >= 255) { d[dp++] = 255; v -= 255; }
        d[dp++] = (byte)v; return dp;
    }

    // ---- tien ich byte ----
    static byte[] Sub(byte[] a, int o, int n) { var r = new byte[n]; Buffer.BlockCopy(a, o, r, 0, n); return r; }
    static uint BE32(byte[] b, int p) { return (uint)(b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]); }
    static long BE64(byte[] b, int p) { return ((long)BE32(b, p) << 32) | BE32(b, p + 4); }
    static int LE32(byte[] b, int p) { return BitConverter.ToInt32(b, p); }
    static long LE64(byte[] b, int p) { return BitConverter.ToInt64(b, p); }
    static void PutLE32(byte[] b, int p, int v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, p, 4); }
    static void PutLE64(byte[] b, int p, long v) { Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, p, 8); }
    static void PutBE64(byte[] b, int p, long v) { for (int i = 0; i < 8; i++) b[p + i] = (byte)(v >> (56 - 8 * i)); }
    static void W32(Stream s, int v) { for (int i = 3; i >= 0; i--) s.WriteByte((byte)(v >> (8 * i))); }
    static void W64(Stream s, long v) { for (int i = 7; i >= 0; i--) s.WriteByte((byte)(v >> (8 * i))); }
    static void W32le(Stream s, int v) { s.Write(BitConverter.GetBytes(v), 0, 4); }
}
