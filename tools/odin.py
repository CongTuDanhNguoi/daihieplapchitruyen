"""Đọc/ghi bảng LocData (Odin Serializer, định dạng nhị phân) của Hero's Adventure.

Chỉ hỗ trợ đúng các loại entry bảng này dùng. Gặp loại lạ thì báo lỗi, không đoán.
"""
import struct

E_NAMED_REF, E_UNNAMED_REF, E_END_NODE, E_START_ARR, E_END_ARR = 1, 2, 5, 6, 7
E_NAMED_INT, E_NAMED_STR, E_NAMED_NULL, E_TYPENAME, E_TYPEID, E_EOS = 23, 39, 45, 47, 48, 49
E_NAMED_BOOL, E_NAMED_LONG = 43, 27


class Reader:
    def __init__(self, b):
        self.b, self.p = b, 0

    def u8(self):
        v = self.b[self.p]; self.p += 1; return v

    def i32(self):
        v = struct.unpack_from('<i', self.b, self.p)[0]; self.p += 4; return v

    def i64(self):
        v = struct.unpack_from('<q', self.b, self.p)[0]; self.p += 8; return v

    def string(self):
        flag = self.u8(); n = self.i32()
        if flag == 0:
            s = self.b[self.p:self.p + n].decode('latin-1'); self.p += n
        else:
            s = self.b[self.p:self.p + 2 * n].decode('utf-16-le', 'surrogatepass'); self.p += 2 * n
        return s

    def typeentry(self):
        t = self.u8()
        if t == E_TYPENAME:
            self.i32(); self.string()
        elif t == E_TYPEID:
            self.i32()
        elif t == 46:  # UnnamedNull
            pass
        else:
            raise ValueError(f'type entry lạ {t} tại {self.p - 1}')


def write_str(s):
    raw = s.encode('utf-16-le', 'surrogatepass')
    return bytes([1]) + struct.pack('<i', len(raw) // 2) + raw


def records(b):
    """Sinh (dict trường, {tên trường: (vị trí đầu, vị trí cuối) của giá trị string}) cho mỗi LocData."""
    r = Reader(b)
    assert r.u8() == E_NAMED_REF; r.string(); r.typeentry(); r.i32()
    assert r.u8() == E_START_ARR; n = r.i64()
    for _ in range(n):
        t = r.u8()
        assert t == E_UNNAMED_REF, (t, r.p)
        r.typeentry(); r.i32()
        rec, spans = {}, {}
        while True:
            t = r.u8()
            if t == E_END_NODE:
                break
            name = r.string()
            if t == E_NAMED_STR:
                s0 = r.p; rec[name] = r.string(); spans[name] = (s0, r.p)
            elif t == E_NAMED_INT:
                rec[name] = r.i32()
            elif t == E_NAMED_LONG:
                rec[name] = r.i64()
            elif t == E_NAMED_BOOL:
                rec[name] = r.u8() != 0
            elif t == E_NAMED_NULL:
                rec[name] = None
            else:
                raise ValueError(f'entry lạ {t} ({name}) tại {r.p}')
        yield rec, spans
    assert r.u8() == E_END_ARR
    assert r.u8() == E_END_NODE


def patch(b, new_vi, field='VI'):
    """Trả bytes mới với trường `field` của các Uid trong new_vi được thay. Trường null hoặc thiếu thì bỏ qua (trả về danh sách)."""
    out, last, missing = [], 0, []
    for rec, spans in records(b):
        uid = rec.get('Uid')
        if uid in new_vi:
            if field in spans:
                s0, s1 = spans[field]
                out.append(b[last:s0]); out.append(write_str(new_vi[uid])); last = s1
            else:
                missing.append(uid)
    out.append(b[last:])
    return b''.join(out), missing
