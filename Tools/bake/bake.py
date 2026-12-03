"""Bake the procedural canvas art of Prototype/index.html into PNG sprites for Unity.

Reuses the prototype's own drawing code (dishes, static layer) so the Unity
version looks the same. Renders each target with headless Edge/Chrome.

Usage:  python Tools/bake/bake.py [target ...]
"""
import os
import pathlib
import struct
import subprocess
import sys
import tempfile
import zlib

ROOT = pathlib.Path(__file__).resolve().parents[2]
SRC = ROOT / "Prototype" / "index.html"
GEN = ROOT / "Tools" / "bake" / "_bake.generated.html"
OUT_DISH = ROOT / "Assets" / "Art" / "Dishes"
OUT_SPR = ROOT / "Assets" / "Art" / "Sprites"

BROWSERS = [
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
]

RADII = [14, 19, 25, 32, 40, 49, 58, 68, 80, 94, 110]
DISH_SIZE = [128, 128, 256, 256, 256, 512, 512, 512, 512, 512, 512]

# name -> (width, height) in output pixels
TARGETS = {f"dish_{i:02d}": (DISH_SIZE[i], DISH_SIZE[i]) for i in range(len(RADII))}
TARGETS.update({
    "frame": ((520 + 128) * 2, (940 + 128) * 2),
    "page_grad": (512, 512),
    "page_tile": (360, 280),
    "ui_btn": (136, 136),
    "icon_sound_on": (96, 96),
    "icon_sound_off": (96, 96),
    "icon_restart": (96, 96),
    "card": (192, 192),
    "cta_teal": (192, 104),
    "cta_gold": (192, 104),
    "toast": (688, 168),
    "item": (96, 96),
    "badge": (120, 52),
    "hand": (120, 56),
    "circle": (128, 128),
    "dash_h": (72, 8),
    "dash_v": (8, 56),
    "white": (8, 8),
    "glow_v": (8, 64),
    # second wave: helpers, album, polish
    "icon_spoon": (96, 96),
    "icon_shake": (96, 96),
    "icon_album": (96, 96),
    "star_on": (96, 96),
    "star_off": (96, 96),
    "card_shadow": (392, 392),
    "cta_teal_down": (192, 104),
    "cta_gold_down": (192, 104),
    "slider_bg": (96, 24),
    "slider_fill": (96, 24),
    "knob": (60, 60),
    # third wave: the guest (apa) and tutorial arrow
    "guest_wait": (256, 256),
    "guest_happy": (256, 256),
    "guest_sad": (256, 256),
    "arrow": (64, 80),
})
# Closed-eye versions for blinking (only dishes whose eyes are open)
BLINKING = [0, 2, 3, 5, 6, 7, 9]
TARGETS.update({f"dishblink_{i:02d}": (DISH_SIZE[i], DISH_SIZE[i]) for i in BLINKING})
# Emotions: scared (kazan almost full), squint (hard hit), happy (just merged)
MOODS = ["scared", "squint", "happy"]
TARGETS.update({f"dish{m}_{i:02d}": (DISH_SIZE[i], DISH_SIZE[i]) for m in MOODS for i in range(len(RADII))})

BAKE_JS = r"""
const NAME = decodeURIComponent(location.hash.slice(1));
const cv = document.getElementById('c');
function MK(w, h) {
  cv.width = w; cv.height = h; cv.style.width = w + 'px'; cv.style.height = h + 'px';
  const g = cv.getContext('2d'); g.lineJoin = 'round'; g.lineCap = 'round'; return g;
}
function pill(g, x, y, w, h) { rrect(g, x, y, w, h, h / 2); }
function svgIcon(g, fills, strokes, lw) {
  g.scale(4, 4); g.fillStyle = '#fff'; g.strokeStyle = '#fff'; g.lineWidth = lw;
  for (const d of fills) g.fill(new Path2D(d));
  for (const d of strokes) g.stroke(new Path2D(d));
}
// shims for buildStatic()
let S = 2, staticLayer = null;
const cvs = { width: WORLD_W * 2, height: WORLD_H * 2 };

const T_ = {
  frame() {
    const K = 2, M = 64, g = MK((WORLD_W + 2 * M) * K, (WORLD_H + 2 * M) * K);
    buildStatic();
    g.scale(K, K); g.translate(M, M);
    rrect(g, -3, -3, WORLD_W + 6, WORLD_H + 6, 23); g.fillStyle = 'rgba(242,193,58,0.55)'; g.fill();
    g.save();
    g.shadowColor = 'rgba(0,0,0,0.45)'; g.shadowBlur = 50 * K; g.shadowOffsetY = 12 * K;
    rrect(g, 0, 0, WORLD_W, WORLD_H, 20); g.fillStyle = '#0a86a8'; g.fill();
    g.restore();
    g.save(); rrect(g, 0, 0, WORLD_W, WORLD_H, 20); g.clip();
    g.drawImage(staticLayer, 0, 0, WORLD_W, WORLD_H);
    g.restore();
  },
  page_grad() {
    const g = MK(512, 512);
    const ry = 410 * Math.SQRT2, rx = 256 * Math.SQRT2;
    g.translate(256, 102); g.scale(rx / ry, 1);
    const gr = g.createRadialGradient(0, 0, 0, 0, 0, ry);
    gr.addColorStop(0, '#14aecb'); gr.addColorStop(0.45, '#0a7c9c'); gr.addColorStop(1, '#04394d');
    g.fillStyle = gr; g.fillRect(-ry * 2, -ry * 2, ry * 4, ry * 4);
  },
  page_tile() {
    const g = MK(360, 280); g.scale(2, 2);
    g.strokeStyle = 'rgba(255,214,90,0.13)'; g.lineWidth = 3;
    hornPath(g, 45, 40, 24); g.stroke(); hornPath(g, 135, 110, 24); g.stroke();
  },
  ui_btn() {
    const g = MK(136, 136); g.scale(4, 4);
    g.beginPath(); g.arc(17, 17, 17, 0, TAU); g.arc(17, 17, 15, 0, TAU, true);
    g.fillStyle = 'rgba(242,193,58,0.85)'; g.fill();
    circ(g, 17, 17, 15); g.fillStyle = 'rgba(0,45,65,0.55)'; g.fill();
  },
  icon_sound_on() {
    svgIcon(MK(96, 96), ['M4 9h4l5-4v14l-5-4H4z'], ['M16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12'], 2.2);
  },
  icon_sound_off() {
    svgIcon(MK(96, 96), ['M4 9h4l5-4v14l-5-4H4z'], ['M16 9l5 6M21 9l-5 6'], 2.2);
  },
  icon_restart() {
    svgIcon(MK(96, 96), [], ['M20 12a8 8 0 1 1-2.4-5.7', 'M20.5 4v5h-5'], 2.6);
  },
  card() {
    const g = MK(192, 192); g.scale(2, 2);
    rrect(g, 0, 0, 96, 96, 24); g.fillStyle = '#e0a91f'; g.fill();
    const gr = g.createLinearGradient(0, 4, 0, 92); gr.addColorStop(0, '#fffaf0'); gr.addColorStop(1, '#f4e7c9');
    rrect(g, 4, 4, 88, 88, 20); g.fillStyle = gr; g.fill();
  },
  cta_teal() { this._cta('#1bb3cf', '#0a7c9c', '#065a72'); },
  cta_gold() { this._cta('#e6b23a', '#c98a12', '#8d5f08'); },
  _cta(c0, c1, sh) {
    const g = MK(192, 104); g.scale(2, 2);
    pill(g, 0, 4, 96, 48); g.fillStyle = sh; g.fill();
    const gr = g.createLinearGradient(0, 0, 0, 48); gr.addColorStop(0, c0); gr.addColorStop(1, c1);
    pill(g, 0, 0, 96, 48); g.fillStyle = gr; g.fill();
  },
  toast() {
    const g = MK(688, 168); g.scale(2, 2);
    rrect(g, 2, 2, 340, 80, 40); g.fillStyle = 'rgba(255,248,230,0.97)'; g.fill();
    g.strokeStyle = '#e0a91f'; g.lineWidth = 4; g.stroke();
  },
  item() {
    const g = MK(96, 96); g.scale(2, 2);
    rrect(g, 0, 0, 48, 48, 12); g.fillStyle = 'rgba(224,169,31,0.12)'; g.fill();
  },
  badge() {
    const g = MK(120, 52); g.scale(2, 2);
    pill(g, 0, 0, 60, 26); g.fillStyle = '#e0a91f'; g.fill();
  },
  hand() {
    const g = MK(120, 56); g.scale(4, 4);
    rrect(g, 1, 1, 28, 12, 6); g.fillStyle = '#f2c448'; g.fill();
    g.strokeStyle = '#8d5f08'; g.lineWidth = 1.5; g.stroke();
  },
  circle() { const g = MK(128, 128); circ(g, 64, 64, 63); g.fillStyle = '#fff'; g.fill(); },
  dash_h() { const g = MK(72, 8); g.fillStyle = '#fff'; g.fillRect(0, 0, 40, 8); },
  dash_v() { const g = MK(8, 56); g.fillStyle = '#fff'; g.fillRect(0, 0, 8, 24); },
  white() { const g = MK(8, 8); g.fillStyle = '#fff'; g.fillRect(0, 0, 8, 8); },
  glow_v() {
    const g = MK(8, 64), gr = g.createLinearGradient(0, 0, 0, 64);
    gr.addColorStop(0, 'rgba(255,255,255,1)'); gr.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = gr; g.fillRect(0, 0, 8, 64);
  },

  icon_spoon() {
    const g = MK(96, 96); g.scale(4, 4); g.fillStyle = '#fff'; g.strokeStyle = '#fff';
    g.save(); g.translate(8.2, 15.8); g.rotate(-Math.PI / 4); ell(g, 0, 0, 5.8, 4.3); g.fill(); g.restore();
    g.lineWidth = 2.6; g.beginPath(); g.moveTo(11.5, 12.5); g.lineTo(20.5, 3.5); g.stroke();
  },
  icon_shake() {
    svgIcon(MK(96, 96), ['M4.5 10.5h15v1a7.5 7.5 0 0 1-15 0z'],
      ['M2.5 10.5h19', 'M3 4l2 2.5', 'M21 4l-2 2.5', 'M12 2.5v3', 'M7 20.5h10'], 2);
  },
  icon_album() {
    svgIcon(MK(96, 96), [], ['M12 6.5C9.5 4.8 6.2 4.5 3 5.5v13c3.2-1 6.5-.7 9 1 2.5-1.7 5.8-2 9-1v-13c-3.2-1-6.5-.7-9 1z', 'M12 6.5v13'], 2);
  },
  star_on() { this._star(['#fff3b0', '#f2c448', '#c98a12'], '#8d5f08'); },
  star_off() { this._star(['rgba(74,42,18,0.16)', 'rgba(74,42,18,0.16)', 'rgba(74,42,18,0.16)'], 'rgba(74,42,18,0.35)'); },
  _star(cols, stroke) {
    const g = MK(96, 96); g.translate(48, 51);
    g.beginPath();
    for (let k = 0; k < 10; k++) {
      const a = -Math.PI / 2 + k * Math.PI / 5, rr = k % 2 ? 18 : 42;
      g.lineTo(Math.cos(a) * rr, Math.sin(a) * rr);
    }
    g.closePath();
    const gr = g.createLinearGradient(0, -42, 0, 36);
    gr.addColorStop(0, cols[0]); gr.addColorStop(0.5, cols[1]); gr.addColorStop(1, cols[2]);
    g.fillStyle = gr; g.fill(); g.lineWidth = 5; g.strokeStyle = stroke; g.stroke();
  },
  card_shadow() {
    // only the blurred shadow of a 96x96 card, 50px of blur room on each side (2x)
    const g = MK(392, 392); g.scale(2, 2);
    g.shadowColor = 'rgba(0,0,0,0.4)'; g.shadowBlur = 80; g.shadowOffsetX = 4000;
    rrect(g, 50 - 2000, 50, 96, 96, 24); g.fillStyle = '#000'; g.fill();
  },
  cta_teal_down() { this._ctaDown('#1bb3cf', '#0a7c9c', '#065a72'); },
  cta_gold_down() { this._ctaDown('#e6b23a', '#c98a12', '#8d5f08'); },
  _ctaDown(c0, c1, sh) {
    const g = MK(192, 104); g.scale(2, 2);
    pill(g, 0, 4, 96, 48); g.fillStyle = sh; g.fill();
    const gr = g.createLinearGradient(0, 3, 0, 51); gr.addColorStop(0, c0); gr.addColorStop(1, c1);
    pill(g, 0, 3, 96, 48); g.fillStyle = gr; g.fill();
  },
  slider_bg() { const g = MK(96, 24); g.scale(2, 2); pill(g, 0, 0, 48, 12); g.fillStyle = 'rgba(74,42,18,0.18)'; g.fill(); },
  slider_fill() {
    const g = MK(96, 24); g.scale(2, 2);
    const gr = g.createLinearGradient(0, 0, 0, 12); gr.addColorStop(0, '#1bb3cf'); gr.addColorStop(1, '#0a7c9c');
    pill(g, 0, 0, 48, 12); g.fillStyle = gr; g.fill();
  },
  knob() {
    const g = MK(60, 60); g.scale(2, 2);
    circ(g, 15, 15, 13); g.fillStyle = rg(g, 11, 11, 1, 15, 15, 13, [[0, '#fff3b0'], [1, '#e0a91f']]); g.fill();
    g.strokeStyle = '#8d5f08'; g.lineWidth = 1.5; g.stroke();
  },

  // The guest: an apa in a white kimeshek (headdress) with an ornamented band; faces in the dishes' style.
  guest_wait() { this._apa('wait'); },
  guest_happy() { this._apa('happy'); },
  guest_sad() { this._apa('sad'); },
  _apa(mood) {
    const g = MK(256, 256); g.translate(128, 134); g.scale(116, 116);
    g.lineJoin = 'round'; g.lineCap = 'round';
    const ink = '#4a2a12';
    // kimeshek: white cloth around the face, wide at the shoulders
    g.beginPath();
    g.moveTo(-0.7, 0.98); g.bezierCurveTo(-1.0, 0.4, -0.92, -0.58, -0.5, -0.82);
    g.bezierCurveTo(-0.2, -1.0, 0.2, -1.0, 0.5, -0.82);
    g.bezierCurveTo(0.92, -0.58, 1.0, 0.4, 0.7, 0.98); g.closePath();
    g.fillStyle = rg(g, -0.3, -0.45, 0.1, 0, 0, 1.05, [[0, '#ffffff'], [1, '#e6dcc6']]); g.fill();
    g.strokeStyle = ink; g.lineWidth = 0.05; g.stroke();
    // ornamented band over the forehead
    g.beginPath(); g.ellipse(0, -0.36, 0.66, 0.4, 0, Math.PI * 1.1, Math.PI * 1.9);
    g.strokeStyle = '#b8322a'; g.lineWidth = 0.11; g.stroke();
    g.strokeStyle = '#f2c448'; g.lineWidth = 0.025; g.stroke();
    for (let k = 0; k <= 6; k++) {
      const a = Math.PI * (1.14 + k * 0.12);
      circ(g, Math.cos(a) * 0.66, -0.36 + Math.sin(a) * 0.4, 0.028); g.fillStyle = '#f2c448'; g.fill();
    }
    // face, with grey hair peeking out under the band
    ell(g, 0, 0.14, 0.5, 0.56);
    g.fillStyle = rg(g, -0.15, -0.05, 0.05, 0, 0.14, 0.56, [[0, '#f9d9b8'], [1, '#e6ad84']]); g.fill();
    g.save(); ell(g, 0, 0.14, 0.5, 0.56); g.clip();
    ell(g, 0, -0.42, 0.56, 0.2); g.fillStyle = '#d8d2c8'; g.fill();
    g.strokeStyle = '#b9b1a4'; g.lineWidth = 0.02;
    for (const x of [-0.2, 0, 0.2]) { g.beginPath(); g.moveTo(x - 0.08, -0.3); g.quadraticCurveTo(x, -0.36, x + 0.08, -0.28); g.stroke(); }
    g.restore();
    ell(g, 0, 0.14, 0.5, 0.56); g.strokeStyle = ink; g.lineWidth = 0.045; g.stroke();
    // laugh lines at the eye corners
    g.strokeStyle = 'rgba(120,60,30,0.45)'; g.lineWidth = 0.018;
    for (const sx of [-1, 1]) {
      g.beginPath(); g.moveTo(sx * 0.33, 0.1); g.lineTo(sx * 0.4, 0.07); g.stroke();
      g.beginPath(); g.moveTo(sx * 0.33, 0.14); g.lineTo(sx * 0.4, 0.15); g.stroke();
    }
    if (mood === 'wait') drawFace(g, { s: 0.5, y: 0.14, e: 'n', m: 'smile' });
    else if (mood === 'happy') drawFace(g, { s: 0.5, y: 0.14, e: 'h', m: 'big' });
    else {
      // left without being served: worried brows, small eyes, frown
      g.save(); g.translate(0, 0.14); g.scale(0.8, 0.8);
      g.fillStyle = 'rgba(255,96,110,0.3)';
      ell(g, -0.44, 0.16, 0.12, 0.07); g.fill(); ell(g, 0.44, 0.16, 0.12, 0.07); g.fill();
      g.strokeStyle = '#2a160c'; g.fillStyle = '#2a160c'; g.lineWidth = 0.05;
      for (const sx of [-1, 1]) {
        g.beginPath(); g.moveTo(sx * 0.38, -0.12); g.lineTo(sx * 0.16, -0.2); g.stroke();
        ell(g, sx * 0.27, 0.01, 0.06, 0.075); g.fill();
      }
      g.lineWidth = 0.045; g.beginPath(); g.arc(0, 0.27, 0.1, Math.PI * 1.15, Math.PI * 1.85); g.stroke();
      g.restore();
    }
  },
  arrow() {
    const g = MK(64, 80);
    g.beginPath();
    g.moveTo(22, 4); g.lineTo(42, 4); g.lineTo(42, 40); g.lineTo(58, 40); g.lineTo(32, 76); g.lineTo(6, 40); g.lineTo(22, 40); g.closePath();
    const gr = g.createLinearGradient(0, 0, 0, 80); gr.addColorStop(0, '#fff3b0'); gr.addColorStop(1, '#e0a91f');
    g.fillStyle = gr; g.fill(); g.lineJoin = 'round'; g.strokeStyle = '#8d5f08'; g.lineWidth = 4; g.stroke();
  },
};

const MOODS = {
  scared: { e: 'w', m: 'wob', sweat: 1 },
  squint: { e: 'x', m: 'o' },
  happy: { e: 'h', m: 'big' },
};
// wait for pictures (beshbarmak.jpg) before drawing
window.addEventListener('load', () => {
if (NAME.startsWith('dish')) {
  const kind = NAME.slice(4, NAME.indexOf('_'));
  const i = parseInt(NAME.split('_')[1], 10), size = +NAME.split('@')[1];
  if (kind === 'blink') DISHES[i].face.e = 'h';
  if (MOODS[kind]) Object.assign(DISHES[i].face, MOODS[kind]);
  MK(size, size).drawImage(makeSprite(i, size), 0, 0);
} else {
  T_[NAME]();
}
});
"""

PAGE = """<!DOCTYPE html><html><head><meta charset="utf-8">
<base href="../../Prototype/">
<style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}canvas{display:block}</style>
</head><body><canvas id="c"></canvas><script>
'use strict';
const __ls = (() => { try { return window.localStorage; } catch (e) { return { getItem() { return null; }, setItem() {} }; } })();
%s
%s
</script></body></html>"""


def extract_drawing_code(html: str) -> str:
    js = html[html.index("<script>") + len("<script>"): html.rindex("</script>")]
    a = js.index("const TAU")
    b = js.rindex("// ====", 0, js.index("//  Звук"))
    c = js.index("function panel(")
    d = js.index("function buildStatic(")
    e = js.index("\n}\n", d) + 3
    return (js[a:b] + "\n" + js[c:d] + js[d:e]).replace("localStorage", "__ls")


def png_info(path: pathlib.Path):
    data = path.read_bytes()
    assert data[:8] == b"\x89PNG\r\n\x1a\n", "not a PNG"
    pos, w, h, ctype, idat = 8, 0, 0, 0, b""
    while pos < len(data):
        (length,) = struct.unpack(">I", data[pos:pos + 4])
        kind = data[pos + 4:pos + 8]
        body = data[pos + 8:pos + 8 + length]
        if kind == b"IHDR":
            w, h, _, ctype = struct.unpack(">IIBB", body[:10])
        elif kind == b"IDAT":
            idat += body
        pos += 12 + length
    raw = zlib.decompress(idat)
    if ctype != 6:
        return w, h, ctype, 1.0  # opaque RGB
    # Undo PNG row filters to count visible (alpha > 0) pixels; a blank bake means a JS error.
    bpp, stride = 4, w * 4
    prev, visible, i = bytearray(stride), 0, 0
    for _ in range(h):
        ftype, row = raw[i], bytearray(raw[i + 1:i + 1 + stride])
        i += 1 + stride
        for x in range(stride):
            a = row[x - bpp] if x >= bpp else 0
            b = prev[x]
            c = prev[x - bpp] if x >= bpp else 0
            if ftype == 1:
                row[x] = (row[x] + a) & 255
            elif ftype == 2:
                row[x] = (row[x] + b) & 255
            elif ftype == 3:
                row[x] = (row[x] + ((a + b) >> 1)) & 255
            elif ftype == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                row[x] = (row[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        visible += sum(1 for k in range(3, stride, 4) if row[k])
        prev = row
    return w, h, ctype, visible / (w * h)


def main():
    browser = next((b for b in BROWSERS if os.path.exists(b)), None)
    if not browser:
        sys.exit("Edge/Chrome not found")
    GEN.write_text(PAGE % (extract_drawing_code(SRC.read_text(encoding="utf-8")), BAKE_JS), encoding="utf-8")
    OUT_DISH.mkdir(parents=True, exist_ok=True)
    OUT_SPR.mkdir(parents=True, exist_ok=True)
    names = sys.argv[1:] or list(TARGETS)
    profile = tempfile.mkdtemp(prefix="bake-profile-")
    failed = []
    for name in names:
        w, h = TARGETS[name]
        out = (OUT_DISH if name.startswith("dish") else OUT_SPR) / f"{name}.png"
        frag = f"{name}@{w}" if name.startswith("dish") else name
        url = GEN.as_uri() + "#" + frag
        subprocess.run([
            browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run",
            "--force-device-scale-factor=1", "--default-background-color=00000000",
            f"--user-data-dir={profile}", f"--window-size={w},{h}", f"--screenshot={out}", url,
        ], check=True, timeout=90, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        iw, ih, ctype, cover = png_info(out)
        ok = (iw, ih) == (w, h) and ctype in (2, 6) and cover > 0.01
        print(f"{'ok ' if ok else 'BAD'} {out.relative_to(ROOT)} {iw}x{ih} visible={cover:.0%}")
        if not ok:
            failed.append(name)
    if failed:
        sys.exit(f"failed: {failed}")


if __name__ == "__main__":
    main()
