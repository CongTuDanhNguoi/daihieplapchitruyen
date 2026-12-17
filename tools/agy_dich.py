"""Dịch thô hàng loạt bằng Antigravity CLI (agy), rồi kiểm và nạp bằng dich.py.

  python tools/agy_dich.py --pha thuat-ngu --so 10 --song-song 3
  python tools/agy_dich.py --pha van --nhom Story --so 20

Mỗi lô: ghi data/lo/<ten>.txt, gọi `agy -p` kèm luật data/luat_dich.md, lưu JSON vào <ten>.vi.json,
rồi nạp mục đạt. Mục hỏng tự được lấy lại ở lần chạy sau (tối đa 3 lần), chi tiết ở data/loi.tsv.
"""
import argparse, json, subprocess, sys, threading, time
from concurrent.futures import ThreadPoolExecutor
import dich

LOCK = threading.Lock()
PROMPT = ("Đọc kỹ luật dịch trong file {luat}, rồi dịch mọi mục trong file {lo} sang tiếng Việt theo đúng luật đó. "
          "Không sửa, không tạo file nào. Trả về JSON {{\"items\":[{{\"id\":..., \"vi\":...}}]}} gồm đủ mọi id.")


def run_agy(ten, timeout):
    lo = dich.DATA / "lo" / f"{ten}.txt"
    cmd = ["agy", "-p", PROMPT.format(luat=dich.DATA / "luat_dich.md", lo=lo),
           "--add-dir", str(dich.ROOT), "--json-schema", str(dich.DATA / "schema.json"),
           "--output-format", "json", "--print-timeout", f"{timeout}s"]
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", timeout=timeout + 60)
    out = json.loads(p.stdout)
    if out.get("status") != "SUCCESS":
        raise RuntimeError(f"agy status={out.get('status')}: {p.stderr[:200]}")
    items = json.loads(out["response"])["items"]
    (dich.DATA / "lo" / f"{ten}.vi.json").write_text(
        json.dumps({x["id"]: x["vi"] for x in items}, ensure_ascii=False, indent=0), encoding="utf-8")


def work(lo, pha, texts, timeout):
    with LOCK:
        ten = dich.write_lo(lo, pha)
    t0 = time.time()
    try:
        run_agy(ten, timeout)
    except Exception as e:  # lô hỏng thì bỏ qua, lần chạy sau lấy lại
        print(f"[{ten}] agy lỗi: {str(e)[:200]}", flush=True)
        return 0, len(lo)
    with LOCK:
        ok, bad = dich.nap(ten, texts)
    print(f"[{ten}] {len(lo)} mục, nạp {ok}, lỗi {bad}, {time.time() - t0:.0f}s", flush=True)
    return ok, bad


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser()
    ap.add_argument("--pha", choices=["thuat-ngu", "van"], required=True)
    ap.add_argument("--nhom")
    ap.add_argument("--so", type=int, default=5, help="số lô tối đa lần này")
    ap.add_argument("--song-song", type=int, default=3)
    ap.add_argument("--co", type=int, default=1200)
    ap.add_argument("--timeout", type=int, default=900)
    a = ap.parse_args()
    (dich.DATA / "luat_dich.md").write_text(dich.system_prompt(), encoding="utf-8")
    (dich.DATA / "schema.json").write_text(json.dumps(dich.SCHEMA), encoding="utf-8")
    texts = {t["i"]: t for t in dich.load_texts()}
    los = dich.make_los(a.pha, a.nhom, a.co)[:a.so]
    print(f"{len(los)} lô, {sum(map(len, los))} mục", flush=True)
    with ThreadPoolExecutor(a.song_song) as ex:
        res = list(ex.map(lambda lo: work(lo, a.pha, texts, a.timeout), los))
    print(f"Xong: nạp {sum(r[0] for r in res)}, lỗi {sum(r[1] for r in res)}")


if __name__ == "__main__":
    main()
