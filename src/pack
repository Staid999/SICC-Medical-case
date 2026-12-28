"""Builds the medical SICC bundle from your own game files. The original is only read."""
import hashlib, json, sys
from pathlib import Path
import UnityPy
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
SPT = Path(sys.argv[1] if len(sys.argv) > 1 else r"F:\SPT")
GAME = SPT / "EscapeFromTarkov_Data" / "StreamingAssets" / "Windows"
ORIGINAL = "assets/content/items/containers/item_container_lopouch/item_container_lopouch.bundle"
NEW_KEY = "sicc_medical/item_container_sicc_medical.bundle"

def recolor(source):
    """Turns the original SICC colour map into the medical one, keeping its alpha."""
    src = source.convert("RGBA")
    a = np.array(src).astype(float)
    r,g,b = a[...,0],a[...,1],a[...,2]
    L = .299*r+.587*g+.114*b
    red = (r > 42) & (r > 1.45*g) & (r > 1.4*b)
    # black fabric -> off-white, keeping weave, stitching and wear
    body = np.clip(152 + (L-36)*1.7, 60, 212)
    out = np.stack([body, body*.985, body*.94], -1)
    reds = np.stack([np.clip(r*1.6,0,215), g*.8, b*.8], -1)
    out[red] = reds[red]
    img = Image.fromarray(out.astype(np.uint8))
    # patches: red square with white cross, shaded by the fabric detail
    S = 4
    mask = Image.new('L', (512*S,256*S)); layer = Image.new('RGB', mask.size)
    m, d = ImageDraw.Draw(mask), ImageDraw.Draw(layer)
    for cx,cy,s in [(105,42,38),(305,105,56)]:
        h=s/2; box=[(cx-h)*S,(cy-h)*S,(cx+h)*S,(cy+h)*S]
        m.rounded_rectangle(box, 4*S, fill=255); d.rounded_rectangle(box, 4*S, fill=(168,28,32))
        d.rounded_rectangle([box[0]+2*S,box[1]+2*S,box[2]-2*S,box[3]-2*S], 3*S, outline=(215,205,190), width=S)
        l,t = s*.34, s*.11
        for w,hh in [(l,t),(t,l)]:
            d.rectangle([(cx-w)*S,(cy-hh)*S,(cx+w)*S,(cy+hh)*S], fill=(240,238,230))
    mask = mask.resize((512,256), Image.LANCZOS); layer = np.array(layer.resize((512,256), Image.LANCZOS)).astype(float)
    blur = np.array(Image.fromarray(L.astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))).astype(float)
    shade = np.clip(1 + (L-blur)/70, .8, 1.2)[...,None]
    img.paste(Image.fromarray(np.clip(layer*shade,0,255).astype(np.uint8)), (0,0), mask)
    final = img.convert("RGBA")
    final.putalpha(src.getchannel("A"))
    return final

def find_dependencies():
    for f in list(GAME.glob("*.json")) + list(GAME.parent.glob("*.json")):
        try:
            data = json.loads(f.read_text(encoding="utf-8-sig"))
        except Exception:
            continue
        if isinstance(data, dict) and ORIGINAL in data:
            return data[ORIGINAL].get("Dependencies", [])
    sys.exit("STOPPED: could not find the game's bundle manifest. Send me this message.")

deps = find_dependencies()
env = UnityPy.load(str(GAME / ORIGINAL))
bundle = env.file

# Give the copy its own internal ID so it can load next to the normal SICC
old_names = [n for n in bundle.files if n.startswith("CAB-") and "." not in n]
renames = {o: "CAB-" + hashlib.md5(("sicc-medical-" + o).encode()).hexdigest() for o in old_names}
def renamed(text):
    for old, new in renames.items():
        text = text.replace(old, new)
    return text

swapped = False
for obj in env.objects:
    kind = obj.type.name
    if kind not in ("Texture2D", "Mesh", "AssetBundle"):
        continue
    data = obj.read()
    if kind == "AssetBundle":
        data.m_Name = NEW_KEY
        data.m_AssetBundleName = NEW_KEY
        data.save()
        continue
    if kind == "Texture2D" and data.m_Name == "item_container_lopouch_D":
        data.image = recolor(data.image)
        data.save()
        swapped = True
        continue
    stream = getattr(data, "m_StreamData", None)
    if stream and stream.path:
        stream.path = renamed(stream.path)
        data.save()

if not swapped:
    sys.exit("STOPPED: colour texture not found in the bundle.")

files = {}
for name, f in bundle.files.items():
    f.name = renamed(name)
    files[f.name] = f
bundle.files = files

out = HERE / "out"
target = out / "bundles" / NEW_KEY
target.parent.mkdir(parents=True, exist_ok=True)
target.write_bytes(bundle.save(packer="lz4"))
(out / "bundles.json").write_text(json.dumps(
    {"manifest": [{"key": NEW_KEY, "dependencyKeys": deps}]}, indent=2))
print("BUNDLE BUILT:", target)
