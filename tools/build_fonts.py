# Membuat ulang font di EssApp/Resources/Fonts.
# Sumber: npm pack material-symbols @fontsource/roboto ; pip install fonttools brotli
# Pakai: python build_fonts.py <material-symbols-rounded.woff2> <roboto-latin-400-normal.woff2> <roboto-latin-500-normal.woff2> <folder-output>
# Tambah ikon: tambahkan nama di daftar "icons", jalankan, lalu salin codepoint yang dicetak ke Controls/Icons.cs.
import sys
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools import subset
src, rb400, rb500, outdir = sys.argv[1:5]
icons = ["notifications","notifications_off","beach_access","receipt_long","payments","more_time","edit_calendar",
 "calendar_month","swap_horiz","track_changes","forum","groups","chevron_right","photo_camera","image",
 "picture_as_pdf","description","warning","check_circle","campaign","event","edit_note","fact_check"]
f = TTFont(src)
cmap = f.getBestCmap()
by_glyph = {}
for cp, g in cmap.items():
    if cp >= 0xE000: by_glyph.setdefault(g, []).append(cp)
chosen = {}
for n in icons:
    cps = sorted(by_glyph.get(n, []))
    if not cps: sys.exit(f"missing {n}")
    chosen[n] = cps[0]
inst = instancer.instantiateVariableFont(f, {"FILL":0, "GRAD":0, "opsz":24, "wght":400})
opts = subset.Options(); opts.layout_features = []; opts.notdef_outline = True; opts.flavor = None
s = subset.Subsetter(opts); s.populate(unicodes=list(chosen.values())); s.subset(inst)
inst.flavor = None; inst.save(f"{outdir}/MaterialSymbolsRounded.ttf")
for p, name in ((rb400,"Roboto-Regular.ttf"),(rb500,"Roboto-Medium.ttf")):
    t = TTFont(p); t.flavor = None; t.save(f"{outdir}/{name}")
for n, cp in chosen.items(): print(f"{n}={cp:x}")
