"""
align_lyrics.py - buat lirik sinkron PER KATA (Enhanced LRC / .elrc) dari lirik per baris.

Cara kerja:
  1. Untuk setiap file audio, cari lirik per baris yang sudah ada:
       - file .lrc di folder yang sama (nama sama, "Artis - Judul", atau "Judul - Artis"), atau
       - tag LYRICS di dalam file audio.
  2. Whisper (lewat stable-ts) mendengarkan audio dan mencocokkan setiap kata dari lirik itu
     (forced alignment, bukan transkripsi: teks lirik tidak diubah).
  3. Hasilnya disimpan sebagai  <nama file audio>.elrc  di samping lagu. Plugin Spicy Lyrics
     mengutamakan file .elrc dibanding .lrc, jadi lirik langsung menyala per kata.

Baris yang hasil penyelarasannya meragukan (meleset jauh dari waktu baris aslinya) disimpan tanpa
waktu per kata. Untuk baris itu plugin memakai estimasi seperti biasa.

Contoh:
  tools\\.venv\\Scripts\\python tools\\align_lyrics.py "C:\\Users\\kamu\\Music"
  tools\\.venv\\Scripts\\python tools\\align_lyrics.py "D:\\Musik\\Taylor Swift - Style.flac" --force
"""

import argparse
import re
import sys
import time
import unicodedata
from pathlib import Path

AUDIO_EXTS = {".flac", ".mp3", ".wav", ".ogg", ".opus", ".aiff", ".aif"}
SIDECAR_EXTS = [".ttml", ".elrc", ".lrc"]
SAMPLE_RATE = 16000

# Kata umum bahasa Indonesia, untuk menebak bahasa lagu kalau --lang auto
ID_WORDS = set("""yang aku kau kamu dan di ke tak tidak ini itu cinta hati kita kami akan untuk dengan sudah
bila ku mu dia saja lagi selalu hanya ada jangan bukan pernah tanpa dalam karena seperti semua
masih ingin rindu sayang hari malam engkau kini nanti mungkin biar takkan bersama""".split())


# ----------------------------------------------------------------------------- util nama

def norm(s: str, loose: bool) -> str:
    """Huruf kecil, hanya huruf/angka. loose = buang juga teks dalam (...) / [...]."""
    if not s:
        return ""
    if loose:
        s = re.sub(r"\([^)]*\)|\[[^\]]*\]", " ", s)
    s = unicodedata.normalize("NFKC", s).lower()
    return "".join(ch for ch in s if ch.isalnum())


def primary_artist(a: str) -> str:
    return re.split(r"\s*(?:,|;|/|\bfeat\.?|\bft\.?|\bfeaturing\b)\s*", a or "", flags=re.I)[0]


def split_dash(s: str):
    return [x.strip() for x in s.split(" - ") if x.strip()]


# ----------------------------------------------------------------------------- tag audio

def read_tags(path: Path):
    """Kembalikan (judul, artis, lirik_dari_tag)."""
    try:
        import mutagen
        f = mutagen.File(str(path))
    except Exception:
        return "", "", ""
    if f is None or f.tags is None:
        return "", "", ""
    tags = f.tags
    title = artist = lyrics = ""
    try:
        if hasattr(tags, "getall"):  # ID3 (mp3)
            t = tags.get("TIT2"); title = str(t.text[0]) if t else ""
            a = tags.get("TPE1"); artist = str(a.text[0]) if a else ""
            uslt = tags.getall("USLT")
            lyrics = uslt[0].text if uslt else ""
        else:  # Vorbis comment (flac / ogg / opus)
            def first(*keys):
                for k in keys:
                    v = tags.get(k) or tags.get(k.lower())
                    if v:
                        return str(v[0])
                return ""
            title = first("TITLE")
            artist = first("ARTIST")
            lyrics = first("LYRICS", "UNSYNCEDLYRICS", "SYNCEDLYRICS")
    except Exception:
        pass
    return title, artist, lyrics


# ----------------------------------------------------------------------------- cari lirik

def find_sidecar(audio: Path, title: str, artist: str):
    """Logika yang sama dengan plugin (LyricsProvider.FindLocal / FindSidecarFuzzy)."""
    d, base = audio.parent, audio.stem
    names = [base]
    if title and artist:
        names.append(re.sub(r'[\\/:*?"<>|]', "_", f"{artist} - {title}"))
    for n in names:
        for ext in SIDECAR_EXTS:
            p = d / (n + ext)
            if p.exists():
                return p

    pairs = []
    if title and artist:
        pairs.append((title, artist))
    parts = split_dash(base)
    if len(parts) == 2:
        pairs += [(parts[1], parts[0]), (parts[0], parts[1])]

    best, best_score = None, 10**9
    for p in d.iterdir():
        ext = p.suffix.lower()
        if ext not in SIDECAR_EXTS or not p.is_file():
            continue
        segs = split_dash(p.stem)
        for t, a in pairs:
            tl, tf, ar = norm(t, True), norm(t, False), norm(primary_artist(a), False)
            if not tl or not ar:
                continue
            for i, s in enumerate(segs):
                if norm(s, True) != tl:
                    continue
                if not any(ar in norm(o, False) for j, o in enumerate(segs) if j != i):
                    continue
                score = (0 if norm(s, False) == tf else 10) + SIDECAR_EXTS.index(ext)
                if score < best_score:
                    best, best_score = p, score
    return best


TS_RE = re.compile(r"\[(\d+):(\d+(?:[.:]\d+)?)\]")


def parse_lrc(text: str):
    """Kembalikan daftar (start_detik, teks) untuk baris yang berisi teks, urut waktu."""
    out = []
    offset = 0.0
    for raw in text.splitlines():
        m = re.match(r"^\s*\[offset:\s*([+-]?\d+)\s*\]", raw, re.I)
        if m:
            offset = int(m.group(1)) / 1000.0
            continue
        stamps, rest = [], raw
        while True:
            m = re.match(r"^\s*\[(\d+):(\d+(?:[.:]\d+)?)\]", rest)
            if not m:
                break
            stamps.append(int(m.group(1)) * 60 + float(m.group(2).replace(":", ".")))
            rest = rest[m.end():]
        if not stamps:
            continue
        rest = re.sub(r"<\d+:\d+(?:\.\d+)?>", "", rest).strip()  # buang tag kata lama, kalau ada
        for st in stamps:
            out.append((st - offset, rest))
    out.sort(key=lambda x: x[0])
    return [(s, t) for s, t in out if t]


# ----------------------------------------------------------------------------- audio

def load_audio(path: Path):
    import numpy as np
    import soundfile as sf
    import soxr
    data, sr = sf.read(str(path), dtype="float32", always_2d=True)
    mono = data.mean(axis=1)
    if sr != SAMPLE_RATE:
        mono = soxr.resample(mono, sr, SAMPLE_RATE, quality="HQ")
    return np.ascontiguousarray(mono, dtype=np.float32)


def guess_lang(lines):
    words = [w for _, t in lines for w in re.findall(r"[a-zA-Z']+", t.lower())]
    if not words:
        return "en"
    ratio = sum(w in ID_WORDS for w in words) / len(words)
    return "id" if ratio > 0.08 else "en"


# ----------------------------------------------------------------------------- penyelarasan

def align_words(model, audio, lines, lang):
    """
    Selaraskan semua baris sekaligus. Kembalikan list per baris: [(kata, mulai, selesai), ...]
    atau None untuk baris yang tidak bisa diselaraskan dengan meyakinkan.
    """
    text = "\n".join(t for _, t in lines)
    result = model.align(audio, text, language=lang, original_split=True,
                         fast_mode=False, verbose=None, regroup=False)
    aligned = [(w.word, float(w.start), float(w.end)) for w in result.all_words()]

    # Petakan ke kata asli lewat urutan karakter (aman walau Whisper memecah/menggabung kata)
    char_times = []  # (mulai, selesai) untuk setiap karakter alfanumerik
    for word, s, e in aligned:
        n = len(norm(word, False))
        char_times += [(s, e)] * n

    out, pos = [], 0
    for start, line in lines:
        words = line.split()
        lw = []
        for w in words:
            n = len(norm(w, False))
            if n == 0 or pos + n > len(char_times):
                lw.append([w, None, None])
                pos += n
                continue
            lw.append([w, char_times[pos][0], char_times[pos + n - 1][1]])
            pos += n
        # kata tanpa huruf (mis. "-") ikut waktu tetangganya
        for i, item in enumerate(lw):
            if item[1] is None:
                prev = next((x for x in reversed(lw[:i]) if x[1] is not None), None)
                nxt = next((x for x in lw[i + 1:] if x[1] is not None), None)
                ref = prev or nxt
                if ref:
                    item[1] = item[2] = ref[2] if prev else ref[1]
        out.append(lw)
    return out


def validate(lines, aligned, max_drift):
    """Buang hasil per baris yang meleset terlalu jauh dari waktu baris di .lrc asli."""
    ok = []
    for i, ((start, _), words) in enumerate(zip(lines, aligned)):
        times = [w for w in words if w[1] is not None]
        if not times:
            ok.append(None)
            continue
        first, last = times[0][1], times[-1][2]
        nxt = lines[i + 1][0] if i + 1 < len(lines) else None
        bad = abs(first - start) > max_drift
        if nxt is not None and first > nxt:
            bad = True
        if last - first <= 0.05 and len(times) > 1:  # semua kata menumpuk di satu titik
            bad = True
        ok.append(None if bad else words)
    return ok


# ----------------------------------------------------------------------------- tulis .elrc

def ts(sec: float) -> str:
    sec = max(0.0, sec)
    m = int(sec // 60)
    return f"{m:02d}:{sec - m * 60:05.2f}"


def write_elrc(path: Path, lines, aligned, title, artist):
    out = []
    if title:
        out.append(f"[ti:{title}]")
    if artist:
        out.append(f"[ar:{artist}]")
    out.append("[by:align_lyrics.py (stable-ts)]")
    for (start, text), words in zip(lines, aligned):
        if not words:
            out.append(f"[{ts(start)}]{text}")
            continue
        parts = []
        for w, s, e in words:
            # <mulai>kata<selesai> -- tag selesai menandai akhir kata (jeda sebelum kata berikutnya)
            parts.append(f"<{ts(s)}>{w}<{ts(e)}>")
        line_start = min(start, words[0][1])
        out.append(f"[{ts(line_start)}]" + " ".join(parts))
    path.write_text("\n".join(out) + "\n", encoding="utf-8")


# ----------------------------------------------------------------------------- main

def collect(paths):
    files = []
    for p in paths:
        p = Path(p)
        if p.is_dir():
            files += sorted(x for x in p.rglob("*") if x.suffix.lower() in AUDIO_EXTS)
        elif p.suffix.lower() in AUDIO_EXTS:
            files.append(p)
    return files


def main():
    ap = argparse.ArgumentParser(description="Buat lirik per kata (.elrc) dari lirik per baris + audio.")
    ap.add_argument("paths", nargs="+", help="file audio atau folder (dicari rekursif)")
    ap.add_argument("--model", default="medium", help="model Whisper: small / medium / large-v3 (default: medium)")
    ap.add_argument("--lang", default="auto", help="kode bahasa (en, id, ...) atau auto")
    ap.add_argument("--force", action="store_true", help="timpa .elrc yang sudah ada")
    ap.add_argument("--max-drift", type=float, default=2.5,
                    help="batas selisih (detik) dengan waktu baris asli sebelum hasil dianggap meleset")
    ap.add_argument("--cpu", action="store_true", help="paksa pakai CPU")
    args = ap.parse_args()

    files = collect(args.paths)
    if not files:
        print("Tidak ada file audio yang didukung (flac/mp3/wav/ogg/opus).")
        return 1

    jobs = []
    for f in files:
        title, artist, tag_lyrics = read_tags(f)
        target = f.with_suffix(".elrc")
        if target.exists() and not args.force:
            print(f"[lewati] {f.name}: {target.name} sudah ada (pakai --force untuk menimpa)")
            continue
        src = find_sidecar(f, title, artist)
        if src is not None and src.suffix.lower() == ".ttml":
            print(f"[lewati] {f.name}: sudah ada {src.name} (TTML)")
            continue
        text, origin = "", ""
        if src is not None and src.suffix.lower() in (".lrc", ".elrc"):
            text, origin = src.read_text(encoding="utf-8-sig", errors="replace"), src.name
        if not parse_lrc(text) and tag_lyrics:
            text, origin = tag_lyrics, "tag LYRICS"
        lines = parse_lrc(text)
        if not lines:
            print(f"[lewati] {f.name}: tidak ada lirik sinkron per baris (.lrc atau tag)")
            continue
        jobs.append((f, title, artist, lines, origin, target))

    if not jobs:
        print("Tidak ada lagu yang perlu diproses.")
        return 0

    import torch
    import stable_whisper
    device = "cuda" if torch.cuda.is_available() and not args.cpu else "cpu"
    print(f"Memuat model Whisper '{args.model}' di {device.upper()} (pertama kali akan mengunduh model)...")
    model = stable_whisper.load_model(args.model, device=device)

    done = 0
    for n, (f, title, artist, lines, origin, target) in enumerate(jobs, 1):
        t0 = time.time()
        lang = guess_lang(lines) if args.lang == "auto" else args.lang
        print(f"[{n}/{len(jobs)}] {f.name}  (lirik: {origin}, bahasa: {lang}, {len(lines)} baris)")
        try:
            audio = load_audio(f)
            aligned = validate(lines, align_words(model, audio, lines, lang), args.max_drift)
        except Exception as ex:
            print(f"    GAGAL: {type(ex).__name__}: {ex}")
            continue
        good = sum(1 for a in aligned if a)
        write_elrc(target, lines, aligned, title, artist)
        done += 1
        print(f"    -> {target.name}: {good}/{len(lines)} baris per kata, {time.time() - t0:.1f} detik")

    print(f"Selesai: {done} file .elrc dibuat.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
