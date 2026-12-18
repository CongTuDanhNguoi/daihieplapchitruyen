"""Pipeline dịch LocData (Hero's Adventure) sang tiếng Việt bằng Claude Message Batches.

Chạy từ thư mục D:\\VietHoa_HerosAdventure bằng .venv\\Scripts\\python:

  python tools/dich.py uoc-luong                     # đếm khối lượng còn lại, không gọi API
  python tools/dich.py gui --pha thuat-ngu --thu 5   # gửi thử 5 request (tốn tiền)
  python tools/dich.py gui --pha thuat-ngu --kho     # chỉ ghi request ra data/kho_request.jsonl để xem, không gửi
  python tools/dich.py nhan                          # tải kết quả các batch đã xong, kiểm, ghi data/vi.tsv
  python tools/dich.py chi-phi                       # chi phí thật đã dùng và ước tính phần còn lại
  python tools/dich.py glossary                      # tạo data/glossary.tsv từ pha thuật ngữ để duyệt tay
  python tools/dich.py xuat                          # ghi data/ban_dich.tsv (UName, VI) cho vao.py

Pha "thuat-ngu": chuỗi ngắn (tên người, chiêu, vật phẩm, nơi chốn). Dịch trước, duyệt glossary, rồi mới chạy
pha "van" (thoại, mô tả). Mỗi request pha "van" kèm phần glossary có trong chính các câu của nó.
"""
import argparse, csv, json, pathlib, re, sys, time
from collections import Counter

ROOT = pathlib.Path(__file__).resolve().parent.parent
DATA = ROOT / "data"
SKILLS = pathlib.Path.home() / ".claude" / "skills"
sys.path.insert(0, str(SKILLS / "han-ngu" / "scripts"))
import soat  # noqa: E402  (bộ soát của skill han-ngu)

csv.field_size_limit(10**9)
HAN = re.compile(r"[\u3400-\u9fff\uf900-\ufaff]")
TERM_PUNCT = re.compile(r"[，。！？、；：…“”「」『』|<>{}\n,.!?;:]")
MODEL = "claude-haiku-5-5"  # người dùng chọn Haiku cho rẻ
# Giá batch (đã giảm 50%), USD / 1 triệu token, theo bảng giá trong skill claude-api (cập nhật 2026-11-03).
# shortcut: phí ghi cache tính bằng giá input thường, nên ước tính hơi thấp; đọc usage thật bằng "chi-phi".
PRICE = {"claude-haiku-5-5": (0.05, 0.25, 0.005),  # giá prompt <=100K token; cache read giả định 10% input
         "claude-opus-5-5": (2.0, 10.0, 0.10), "claude-sonnet-5-5": (1.0, 5.0, 0.05)}  # input, output, cache read
MAX_TRIES = 3
# Nhóm chứa tên riêng: chỉ những nhóm này vào glossary bắt buộc, để từ thường không bị ép cứng trong câu.
NAME_GROUPS = {"CharaName", "ItemName", "KunfuName", "KungfuName", "BuffName", "MapName", "School", "SchoolName"}

GAME_RULES = """# Nhiệm vụ
Bạn dịch chuỗi chữ của game nhập vai võ hiệp 大侠立志传 (Hero's Adventure: Road to Passion) từ tiếng Trung giản thể sang tiếng Việt.
Bản tiếng Việt chính thức hiện tại là văn convert máy, bạn thay nó bằng bản dịch có hồn kiếm hiệp, đọc trôi như văn Việt.

# Đầu vào
Tin nhắn người dùng có:
- "Nhóm": tiền tố mã chuỗi, gợi ý loại nội dung (thoại, mô tả vật phẩm, buff, tên...).
- "Bảng tên riêng bắt buộc" (nếu có): dòng `chữ Hán => tiếng Việt`. Gặp các chữ Hán đó thì dùng đúng bản dịch này.
- Danh sách mục JSON, mỗi mục {"id", "zh", "en"}. Dịch từ "zh". "en" là bản tiếng Anh chính thức, chỉ để hiểu nghĩa khi "zh" mơ hồ, đừng dịch theo câu chữ tiếng Anh.
Các mục liền nhau thường cùng một cảnh hội thoại. Đọc cả danh sách để giữ mạch và xưng hô.

# Quy tắc bắt buộc của game
- Giữ nguyên mọi thẻ và mã: <color=...>, </color>, <size=...>, <#00FF00>, {0}, {1}, %s, [tên_biến]. Không dịch, không bỏ, không thêm.
- Ký tự | ngăn các biến thể câu: bản dịch phải có đúng số dấu | như bản gốc, giữ thứ tự.
- Giữ đúng số lần xuống dòng như bản gốc.
- Không còn chữ Hán nào trong bản dịch.
- Mỗi id đúng một bản dịch. Không gộp, không tách, không bỏ mục.
- Chuỗi ngắn là tên riêng (người, môn phái, chiêu thức, vật phẩm, địa danh): dịch Hán-Việt, viết hoa mỗi âm tiết. Thuật ngữ chung (chân khí, nội lực) viết thường.
- Chữ giao diện ngắn (nút, menu, nhãn chỉ số) dùng tiếng Việt hiện đại, ngắn gọn.
- Chỉ trả JSON theo schema, không lời giải thích.
"""

SCHEMA = {
    "type": "object",
    "properties": {"items": {"type": "array", "items": {
        "type": "object",
        "properties": {"id": {"type": "string"}, "vi": {"type": "string"}},
        "required": ["id", "vi"], "additionalProperties": False}}},
    "required": ["items"], "additionalProperties": False,
}


# ---------- dữ liệu ----------

def load_texts():
    """Danh sách chuỗi Trung duy nhất cần dịch, giữ thứ tự xuất hiện. Trả list dict {i, zh, en, unames}."""
    seen, out = {}, []
    for r in csv.DictReader(open(DATA / "loc_goc.tsv", encoding="utf-8"), delimiter="\t"):
        zh = r["SChinese"]
        if not HAN.search(zh):
            continue
        if zh in seen:
            out[seen[zh]]["unames"].append(r["UName"])
            continue
        seen[zh] = len(out)
        out.append({"i": len(out), "zh": zh, "en": r["English"], "unames": [r["UName"]],
                    "nhom": re.split(r"[_\-0-9]", r["UName"])[0] or "?"})
    return out


def pha_of(t):
    zh = t["zh"]
    return "thuat-ngu" if len(zh) <= 8 and not TERM_PUNCT.search(zh) else "van"


def load_vi():
    p = DATA / "vi.tsv"
    if not p.exists():
        return {}
    return {int(r["i"]): r["vi"] for r in csv.DictReader(open(p, encoding="utf-8"), delimiter="\t")}


def append_vi(rows):
    p = DATA / "vi.tsv"
    new = not p.exists()
    with open(p, "a", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        if new:
            w.writerow(["i", "vi"])
        w.writerows(rows)


def load_state():
    p = DATA / "batches.json"
    return json.loads(p.read_text(encoding="utf-8")) if p.exists() else {"batches": [], "tries": {}, "usage": []}


def save_state(st):
    (DATA / "batches.json").write_text(json.dumps(st, ensure_ascii=False, indent=1), encoding="utf-8")


def load_glossary():
    p = DATA / "glossary.tsv"
    if not p.exists():
        return []
    rows = [(r["han"], r["viet"]) for r in csv.DictReader(open(p, encoding="utf-8"), delimiter="\t")
            if r.get("han") and r.get("viet") and len(r["han"]) >= 2]
    return sorted(rows, key=lambda x: -len(x[0]))


# ---------- prompt ----------

def system_prompt():
    skill = (SKILLS / "han-ngu" / "SKILL.md").read_text(encoding="utf-8")
    skill = skill.split("\n---\n", 1)[1] if skill.startswith("---") else skill
    skill = skill.split("## 8.")[0]  # bỏ phần quy trình dùng script, không áp cho pipeline
    hanhvan = (SKILLS / "hanhvan" / "SKILL.md").read_text(encoding="utf-8")
    hanhvan = hanhvan.split("## Điều cấm cứng", 1)[1].split("## Quy trình", 1)[0]
    ref = SKILLS / "han-ngu" / "references"
    return "\n\n".join([
        GAME_RULES,
        "# Luật dịch /han-ngu\n" + skill,
        "# Luật hành văn /hanhvan (kế thừa)\n" + hanhvan,
        (ref / "thuat-ngu.md").read_text(encoding="utf-8"),
        (ref / "convert.md").read_text(encoding="utf-8"),
        (ref / "vi-du.md").read_text(encoding="utf-8"),
    ])


def user_message(items, glossary):
    text = "".join(t["zh"] for t in items)
    used = []
    for han, viet in glossary:
        if han in text and not any(han in u for u, _ in used):
            used.append((han, viet))
        if len(used) >= 150:
            break
    mixed = len({t["nhom"] for t in items}) > 1
    parts = [f"Nhóm: {'xem trường nhom của từng mục' if mixed else items[0]['nhom']}"]
    if used:
        parts.append("Bảng tên riêng bắt buộc:\n" + "\n".join(f"{h} => {v}" for h, v in used))
    payload = [{"id": str(t["i"]), "zh": t["zh"], "en": t["en"], **({"nhom": t["nhom"]} if mixed else {})}
               for t in items]
    parts.append("Các mục cần dịch:\n" + json.dumps(payload, ensure_ascii=False))
    return "\n\n".join(parts)


def chunks(items, han_limit, max_items, by_nhom=True):
    cur, n = [], 0
    for t in items:
        h = len(HAN.findall(t["zh"]))
        if cur and (n + h > han_limit or len(cur) >= max_items or (by_nhom and t["nhom"] != cur[0]["nhom"])):
            yield cur
            cur, n = [], 0
        cur.append(t); n += h
    if cur:
        yield cur


def build_requests(pha, limit, model, effort, han_limit):
    texts, vi, st = load_texts(), load_vi(), load_state()
    todo = [t for t in texts if pha_of(t) == pha and t["i"] not in vi
            and st["tries"].get(str(t["i"]), 0) < MAX_TRIES]
    gl = load_glossary() if pha == "van" else []
    system = [{"type": "text", "text": system_prompt(), "cache_control": {"type": "ephemeral"}}]
    max_items = 150 if pha == "thuat-ngu" else 60
    reqs, mapping = [], {}
    stamp = time.strftime("%m%d%H%M")
    for k, items in enumerate(chunks(todo, han_limit, max_items)):
        if limit and k >= limit:
            break
        cid = f"{pha}-{stamp}-{k}"
        mapping[cid] = [t["i"] for t in items]
        reqs.append({"custom_id": cid, "params": {
            "model": model, "max_tokens": 16000, "system": system,
            "output_config": {"effort": effort, "format": {"type": "json_schema", "schema": SCHEMA}},
            "messages": [{"role": "user", "content": user_message(items, gl)}]}})
    return reqs, mapping, len(todo)


# ---------- kiểm bản dịch ----------

def check_item(zh, vi):
    """Trả lỗi cứng (chuỗi) hoặc None. Lỗi cứng thì không nhận bản dịch."""
    if not vi.strip():
        return "rỗng"
    if HAN.search(soat.PLACEHOLDER.sub("", vi)):  # chữ Hán nằm trong thẻ như {NpcJobTalk:自我称呼} là hợp lệ
        return "còn chữ Hán"
    if Counter(soat.PLACEHOLDER.findall(zh)) != Counter(soat.PLACEHOLDER.findall(vi)):
        return "sai thẻ/placeholder"
    if zh.count("|") != vi.count("|"):
        return "sai số dấu |"
    if zh.count("\n") != vi.count("\n"):
        return "sai số dòng"
    return None


def parse_result(texts_by_i, idxs, message):
    """message: dict của Message. Trả (rows nhận, lỗi {i: lý do}, cảnh báo [(i, msg)])."""
    if message["stop_reason"] != "end_turn":
        return [], {i: f"stop_reason={message['stop_reason']}" for i in idxs}, []
    text = next((b["text"] for b in message["content"] if b["type"] == "text"), "")
    try:
        got = {it["id"]: it["vi"] for it in json.loads(text)["items"]}
    except (ValueError, KeyError, TypeError):
        return [], {i: "JSON hỏng" for i in idxs}, []
    rows, errs, warns = [], {}, []
    for i in idxs:
        vi = got.get(str(i))
        if vi is None:
            errs[i] = "thiếu id"; continue
        e = check_item(texts_by_i[i]["zh"], vi)
        if e:
            errs[i] = e; continue
        rows.append([i, vi])
        for m, _, msg in soat.check(vi):
            if m == "lỗi":
                warns.append((i, msg))
    return rows, errs, warns


# ---------- lệnh ----------

def cmd_uoc_luong(a):
    texts, vi = load_texts(), load_vi()
    for pha in ("thuat-ngu", "van"):
        ts = [t for t in texts if pha_of(t) == pha]
        left = [t for t in ts if t["i"] not in vi]
        han = sum(len(HAN.findall(t["zh"])) for t in left)
        print(f"{pha:10s} chuỗi duy nhất {len(ts):6d} | còn {len(left):6d} | chữ Hán còn {han:8d}")
    print(f"system prompt: {len(system_prompt())} ký tự")


def cmd_gui(a):
    st = load_state()
    if any(b["trang_thai"] != "da_nhan" for b in st["batches"]) and not a.kho:
        sys.exit("Còn batch chưa nhận kết quả. Chạy 'nhan' trước để không gửi trùng.")
    reqs, mapping, n = build_requests(a.pha, a.thu, a.model, a.effort, a.co)
    if not reqs:
        sys.exit(f"Pha {a.pha}: không còn gì để gửi.")
    if a.kho:
        with open(DATA / "kho_request.jsonl", "w", encoding="utf-8") as f:
            for r in reqs:
                f.write(json.dumps(r, ensure_ascii=False) + "\n")
        print(f"{len(reqs)} request ({sum(len(v) for v in mapping.values())}/{n} chuỗi) -> data/kho_request.jsonl")
        return
    import anthropic
    client = anthropic.Anthropic()
    for start in range(0, len(reqs), 5000):  # mỗi batch tối đa 100k request / 256 MB; 5000 là để file nhỏ
        part = reqs[start:start + 5000]
        b = client.messages.batches.create(requests=part)
        st["batches"].append({"id": b.id, "pha": a.pha, "model": a.model, "trang_thai": "dang_chay",
                              "map": {r["custom_id"]: mapping[r["custom_id"]] for r in part}})
        for r in part:
            for i in mapping[r["custom_id"]]:
                st["tries"][str(i)] = st["tries"].get(str(i), 0) + 1
        save_state(st)
        print(f"Đã gửi batch {b.id}: {len(part)} request")


def cmd_nhan(a):
    import anthropic
    client = anthropic.Anthropic()
    st = load_state()
    texts = {t["i"]: t for t in load_texts()}
    for b in st["batches"]:
        if b["trang_thai"] == "da_nhan":
            continue
        info = client.messages.batches.retrieve(b["id"])
        if info.processing_status != "ended":
            c = info.request_counts
            print(f"{b['id']}: {info.processing_status}, đang xử lý {c.processing}, xong {c.succeeded}")
            continue
        ok = bad = 0
        loi, canh = [], []
        for res in client.messages.batches.results(b["id"]):
            idxs = b["map"][res.custom_id]
            if res.result.type != "succeeded":
                loi += [(i, res.result.type) for i in idxs]; bad += len(idxs); continue
            msg = res.result.message.model_dump()
            u = msg["usage"]
            st["usage"].append({"model": b["model"], "han": sum(len(HAN.findall(texts[i]["zh"])) for i in idxs),
                                "in": u["input_tokens"], "out": u["output_tokens"],
                                "cr": u.get("cache_read_input_tokens") or 0,
                                "cw": u.get("cache_creation_input_tokens") or 0})
            rows, errs, warns = parse_result(texts, idxs, msg)
            append_vi(rows); ok += len(rows); bad += len(errs)
            loi += list(errs.items()); canh += warns
        with open(DATA / "loi.tsv", "a", encoding="utf-8") as f:
            f.writelines(f"{i}\t{why}\t{texts[i]['zh']!r}\n" for i, why in loi)
        with open(DATA / "canh_bao.tsv", "a", encoding="utf-8") as f:
            f.writelines(f"{i}\t{msg}\n" for i, msg in canh)
        b["trang_thai"] = "da_nhan"
        save_state(st)
        print(f"{b['id']}: nhận {ok} chuỗi, lỗi {bad} (gửi lại được bằng 'gui'), cảnh báo convert {len(canh)}")


def cost(u):
    pin, pout, pcr = PRICE.get(u["model"], PRICE[MODEL])
    return ((u["in"] + u["cw"]) * pin + u["out"] * pout + u["cr"] * pcr) / 1e6


def cmd_chi_phi(a):
    st = load_state()
    if not st["usage"]:
        sys.exit("Chưa có kết quả nào. Gửi thử vài request rồi 'nhan' để đo.")
    spent = sum(cost(u) for u in st["usage"])
    han = sum(u["han"] for u in st["usage"])
    print(f"Đã dùng: ${spent:.2f} cho {han} chữ Hán ({len(st['usage'])} request)")
    vi = load_vi()
    left = sum(len(HAN.findall(t["zh"])) for t in load_texts() if t["i"] not in vi)
    print(f"Còn {left} chữ Hán. Ước tính theo đơn giá vừa đo: ${spent / han * left:.0f}")


def cmd_glossary(a):
    vi = load_vi()
    p = DATA / "glossary.tsv"
    old = {r["han"] for r in csv.DictReader(open(p, encoding="utf-8"), delimiter="\t")} if p.exists() else set()
    add = [(t["zh"], vi[t["i"]], t["nhom"]) for t in load_texts()
           if pha_of(t) == "thuat-ngu" and t["i"] in vi and t["zh"] not in old and len(t["zh"]) >= 2
           and t["nhom"] in NAME_GROUPS]
    new = not p.exists()
    with open(p, "a", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        if new:
            w.writerow(["han", "viet", "nhom"])
        w.writerows(add)
    print(f"Thêm {len(add)} mục vào data/glossary.tsv. Duyệt, sửa cột viet, xóa dòng không phải tên riêng, rồi chạy pha van.")


def cmd_xuat(a):
    vi = load_vi()
    n = 0
    with open(DATA / "ban_dich.tsv", "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, delimiter="\t", lineterminator="\n")
        w.writerow(["UName", "VI"])
        for t in load_texts():
            if t["i"] in vi:
                for u in t["unames"]:
                    w.writerow([u, vi[t["i"]].replace("\n", "\\n")]); n += 1
    print(f"data/ban_dich.tsv: {n} dòng. Vá bằng: python tools/vao.py <config_assets_all.bundle gốc> data/ban_dich.tsv <ra.bundle>")


def make_los(pha, nhom=None, co=1200):
    """Các lô chưa dịch, bỏ mục đã thử hỏng MAX_TRIES lần."""
    vi, tries = load_vi(), load_state()["tries"]
    todo = [t for t in load_texts() if pha_of(t) == pha and t["i"] not in vi and tries.get(str(t["i"]), 0) < MAX_TRIES]
    if nhom:
        todo = [t for t in todo if t["nhom"] == nhom]
    if pha == "thuat-ngu":  # thuật ngữ rải rác nhiều nhóm; gom theo nhóm để lô không vụn
        todo.sort(key=lambda t: t["nhom"])
    return list(chunks(todo, co, 150 if pha == "thuat-ngu" else 60, by_nhom=pha != "thuat-ngu"))


def write_lo(lo, pha):
    (DATA / "lo").mkdir(exist_ok=True)
    ten = f"{pha}-{lo[0]['i']}"
    gl = load_glossary() if pha == "van" else []
    (DATA / "lo" / f"{ten}.txt").write_text(user_message(lo, gl), encoding="utf-8")
    return ten


def nap(ten, texts):
    """Kiểm data/lo/<ten>.vi.json, nạp mục đạt, tăng số lần thử cho mục hỏng. Trả (số nạp, số lỗi)."""
    src = json.loads((DATA / "lo" / f"{ten}.txt").read_text(encoding="utf-8").split("Các mục cần dịch:\n", 1)[1])
    got = json.loads((DATA / "lo" / f"{ten}.vi.json").read_text(encoding="utf-8"))
    msg = {"stop_reason": "end_turn", "content": [{"type": "text", "text": json.dumps(
        {"items": [{"id": k, "vi": v} for k, v in got.items()]}, ensure_ascii=False)}]}
    rows, errs, warns = parse_result(texts, [int(x["id"]) for x in src], msg)
    append_vi(rows)
    if errs:
        st = load_state()
        for i in errs:
            st["tries"][str(i)] = st["tries"].get(str(i), 0) + 1
        save_state(st)
        with open(DATA / "loi.tsv", "a", encoding="utf-8") as f:
            f.writelines(f"{i}\t{why}\t{texts[i]['zh']!r}\t{got.get(str(i))!r}\n" for i, why in errs.items())
    if warns:
        with open(DATA / "canh_bao.tsv", "a", encoding="utf-8") as f:
            f.writelines(f"{i}\t{m}\n" for i, m in warns)
    return len(rows), len(errs)


def cmd_lay(a):
    """Ghi lô tiếp theo ra data/lo/<ten>.txt để dịch tay trong phiên Claude Code."""
    los = make_los(a.pha, a.nhom, a.co)
    if not los:
        sys.exit("Không còn gì để lấy.")
    ten = write_lo(los[0], a.pha)
    print(f"data/lo/{ten}.txt: {len(los[0])} mục. Dịch xong ghi data/lo/{ten}.vi.json dạng {{\"id\": \"bản dịch\"}} rồi chạy: nap {ten}")


def cmd_nap(a):
    ok, bad = nap(a.ten, {t["i"]: t for t in load_texts()})
    print(f"Đã nạp {ok} mục, {bad} lỗi (xem data/loi.tsv, sẽ được lấy lại ở lô sau).")


def selftest():
    t = {1: {"zh": "<color=#FF0000>内伤</color>：每回合损失{0}气血|下次再来", "nhom": "BuffInfo"}}
    good = "<color=#FF0000>Nội thương</color>: mỗi lượt mất {0} khí huyết|Lần sau quay lại"
    msg = lambda txt, sr="end_turn": {"stop_reason": sr, "content": [{"type": "thinking", "thinking": ""},
                                                                    {"type": "text", "text": txt}]}
    rows, errs, _ = parse_result(t, [1], msg(json.dumps({"items": [{"id": "1", "vi": good}]})))
    assert rows == [[1, good]] and not errs, (rows, errs)
    for bad, why in [(good.replace("{0}", ""), "placeholder"), (good.replace("|", " "), "dấu |"),
                     (good + "气", "chữ Hán")]:
        _, errs, _ = parse_result(t, [1], msg(json.dumps({"items": [{"id": "1", "vi": bad}]})))
        assert why in errs[1], (bad, errs)
    _, errs, _ = parse_result(t, [1], msg("{}", "max_tokens"))
    assert "max_tokens" in errs[1]
    _, errs, _ = parse_result(t, [1], msg(json.dumps({"items": []})))
    assert errs[1] == "thiếu id"
    items = [{"i": k, "zh": "甲" * 500, "nhom": "R"} for k in range(5)]
    assert [len(c) for c in chunks(items, 1200, 60)] == [2, 2, 1]
    print("selftest OK")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("uoc-luong"); sub.add_parser("nhan"); sub.add_parser("chi-phi")
    sub.add_parser("glossary"); sub.add_parser("xuat"); sub.add_parser("selftest")
    g = sub.add_parser("gui")
    g.add_argument("--pha", choices=["thuat-ngu", "van"], required=True)
    g.add_argument("--thu", type=int, default=0, help="chỉ gửi N request đầu (chạy thử)")
    g.add_argument("--model", default=MODEL, choices=list(PRICE))
    g.add_argument("--effort", default="medium", choices=["low", "medium", "high"])
    g.add_argument("--co", type=int, default=1200, help="số chữ Hán tối đa mỗi request")
    g.add_argument("--kho", action="store_true", help="chỉ ghi request ra file, không gửi")
    l = sub.add_parser("lay")
    l.add_argument("--pha", choices=["thuat-ngu", "van"], required=True)
    l.add_argument("--nhom", help="chỉ lấy một nhóm, ví dụ Story")
    l.add_argument("--co", type=int, default=1200)
    n = sub.add_parser("nap")
    n.add_argument("ten")
    a = ap.parse_args()
    {"lay": cmd_lay, "nap": cmd_nap, "uoc-luong": cmd_uoc_luong, "gui": cmd_gui, "nhan": cmd_nhan, "chi-phi": cmd_chi_phi,
     "glossary": cmd_glossary, "xuat": cmd_xuat, "selftest": lambda a: selftest()}[a.cmd](a)


if __name__ == "__main__":
    main()
