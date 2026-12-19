"""Generate theme-dark.css from the project's existing stylesheets.

Every rule that sets a literal color is re-emitted under html[data-theme="dark"]
with the color remapped by role (background / text / border), keeping hue.
Run: python gen_dark.py <wwwroot_dir> <out_file>
"""
import colorsys, re, sys, os
import tinycss2

PREFIX = 'html[data-theme="dark"]'
NAMED = {"white": "#ffffff", "black": "#000000"}
HEX = re.compile(r"#([0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})\b")
RGBA = re.compile(r"rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)\s*(?:,\s*([\d.]+)\s*)?\)")
WORD = re.compile(r"(?<![\w-])(white|black)(?![\w-])")

BG_PROPS = {"background", "background-color", "background-image"}
TEXT_PROPS = {"color", "fill", "caret-color", "text-decoration-color", "-webkit-text-fill-color"}
BORDER_PROPS_RE = re.compile(r"^(border(-(top|right|bottom|left|block|inline)(-(start|end))?)?(-color)?|outline(-color)?|column-rule(-color)?|stroke)$")
ACCENT_PROPS = {"accent-color"}
SKIP_PROPS = {"box-shadow", "text-shadow"}

# Hand-picked dark values for design tokens (take priority over the heuristic).
TOKENS = {
    # V4 tokens (re-pointed by theme-v50.css, kept here for pages that skip it)
    "--navy": "#e3eaf6", "--navy-deep": "#08162f", "--ink": "#e3eaf6", "--muted": "#9fb0ca",
    "--accent": "#5b93ea", "--accent-deep": "#3b78d8", "--accent-soft": "#172a4a",
    "--paper": "#131c2b", "--canvas": "#0c1320", "--line": "#26344b", "--subtle": "#182335",
    "--amber": "#e7b25a", "--focus": "#f0b323",
    "--lab-line": "#26344b", "--lab-ink": "#e3eaf6", "--lab-accent": "#5b93ea",
    # V5 emblem palette
    "--seal": "#3b78d8", "--seal-deep": "#08162f", "--seal-soft": "#172a4a", "--seal-hover": "#4f8ae6",
    "--seal-ink": "#dce7fb", "--seal-text": "#a9c8f7", "--seal-soft-hover": "#203a63", "--danger": "#f59a9a", "--danger-bg": "#3b1b20", "--danger-hover": "#4f222a", "--on-star": "#0b2350", "--emblem-bg": "#ffffff", "--nav-bg": "rgb(19 28 43 / .92)",
    "--ribbon": "#d4323f", "--ribbon-hover": "#b8222f", "--star": "#f0b323", "--line-strong": "#3a4d6e",
    "--st-pending": "#6ea2f0", "--st-pending-bg": "#16284a",
    "--st-ok": "#4fc08d", "--st-ok-bg": "#12301f",
    "--st-fix": "#f0787a", "--st-fix-bg": "#3a1a1e",
    "--st-archive": "#9aa8bd", "--st-archive-bg": "#1c2433",
    "--st-warn": "#e7b25a", "--st-warn-bg": "#33270f",
    "--shadow-1": "0 1px 2px rgb(0 0 0 / .4),0 10px 28px -16px rgb(0 0 0 / .7)",
    "--shadow-2": "0 2px 4px rgb(0 0 0 / .45),0 18px 40px -18px rgb(0 0 0 / .8)",
}

def hls_of(rgb):
    r, g, b = (c / 255 for c in rgb)
    return colorsys.rgb_to_hls(r, g, b)

def to_hex(h, l, s, a=None):
    r, g, b = colorsys.hls_to_rgb(h, max(0, min(1, l)), max(0, min(1, s)))
    out = "#%02x%02x%02x" % (round(r * 255), round(g * 255), round(b * 255))
    if a is not None and a < 1:
        out += "%02x" % round(a * 255)
    return out

def parse_hex(h):
    h = h.lstrip("#")
    if len(h) in (3, 4):
        h = "".join(c * 2 for c in h)
    rgb = tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))
    a = int(h[6:8], 16) / 255 if len(h) == 8 else None
    return rgb, a

def remap(rgb, a, role):
    h, l, s = hls_of(rgb)
    if role == "bg":
        if a is not None and a < 0.35:
            # Translucent white overlays on dark mastheads stay as they are.
            return None
        if l <= 0.55:
            return None  # already dark (buttons, masthead): keep
        # light surface -> dark surface; near-white maps to ~10%, tints to ~16-20%
        nl = 0.10 + (1 - l) * 0.55
        if s < 0.3:   # neutral/greyish surface -> unify on the app's forest tint
            return to_hex(218 / 360, nl, 0.10, a)
        return to_hex(h, nl, 0.32, a)  # status tints (warning, error) keep hue
    if role == "text":
        if l >= 0.62:
            return None  # light text (on buttons/masthead): keep
        nl = min(0.9, max(0.62, 1.0 - l * 0.95))  # ink ~0.83, muted ~0.64
        ns = min(s * 1.05, 0.6)
        return to_hex(h, nl, ns, a)
    if role == "border":
        if s > 0.4 and l < 0.75:
            return None if l >= 0.45 else to_hex(h, 0.52, min(s, 0.5), a)  # vivid accent/focus: keep visible
        if l <= 0.45:
            # dark border on dark page: lift it slightly so it stays visible
            if s > 0.25:
                return to_hex(h, max(l, 0.42), min(s, 0.55), a)
            return None
        nl = 0.18 + (1 - l) * 0.45
        return to_hex(218 / 360 if s < 0.3 else h, nl, 0.10 if s < 0.3 else 0.3, a)
    if role == "accent":
        if l < 0.45:
            return to_hex(h, 0.55, min(s, 0.55), a)
        return None
    return None

def recolor(value, role):
    changed = False
    def sub_hex(m):
        nonlocal changed
        rgb, a = parse_hex(m.group(0))
        n = remap(rgb, a, role)
        if n is None:
            return m.group(0)
        changed = True
        return n
    def sub_rgba(m):
        nonlocal changed
        rgb = tuple(int(float(m.group(i))) for i in (1, 2, 3))
        a = float(m.group(4)) if m.group(4) else None
        n = remap(rgb, a, role)
        if n is None:
            return m.group(0)
        changed = True
        return n
    def sub_word(m):
        nonlocal changed
        rgb, a = parse_hex(NAMED[m.group(1)])
        n = remap(rgb, a, role)
        if n is None:
            return m.group(0)
        changed = True
        return n
    out = HEX.sub(sub_hex, value)
    out = RGBA.sub(sub_rgba, out)
    out = WORD.sub(sub_word, out)
    return out, changed

def role_for(prop):
    if prop.startswith("--"):
        p = prop.lower()
        if any(k in p for k in ("line", "border", "rule")):
            return "border"
        if any(k in p for k in ("ink", "text", "muted", "fg")):
            return "text"
        return "bg"
    if prop in BG_PROPS:
        return "bg"
    if prop in TEXT_PROPS:
        return "text"
    if prop in ACCENT_PROPS:
        return "accent"
    if BORDER_PROPS_RE.match(prop):
        return "border"
    return None

def prefix_selector(sel):
    out = []
    for part in sel.split(","):
        p = part.strip()
        if not p:
            continue
        if p.startswith(":root"):
            out.append(PREFIX + p[len(":root"):])
        elif p == "html" or p.startswith("html:") or p.startswith("html "):
            out.append(PREFIX + p[4:])
        else:
            out.append(PREFIX + " " + p)
    return ",".join(out)

def process_rules(rules, indent=""):
    out = []
    for rule in rules:
        if rule.type == "qualified-rule":
            sel = tinycss2.serialize(rule.prelude).strip()
            decls = tinycss2.parse_blocks_contents(rule.content, skip_whitespace=True, skip_comments=True)
            new = []
            for d in decls:
                if d.type != "declaration":
                    continue
                prop = d.lower_name if not d.name.startswith("--") else d.name
                val = tinycss2.serialize(d.value).strip()
                imp = "!important" if d.important else ""
                if prop.startswith("--") and prop in TOKENS:
                    new.append(f"{prop}:{TOKENS[prop]}{imp}")
                    continue
                if prop in SKIP_PROPS:
                    continue
                role = role_for(prop)
                if not role:
                    continue
                nv, ch = recolor(val, role)
                # Re-emit unchanged color declarations too, so later files keep
                # overriding earlier ones exactly as in the light theme.
                new.append(f"{prop}:{nv}{imp}")
            if new:
                out.append(f"{indent}{prefix_selector(sel)}{{{';'.join(new)}}}")
        elif rule.type == "at-rule" and rule.lower_at_keyword in ("media", "supports") and rule.content:
            inner = tinycss2.parse_rule_list(rule.content, skip_whitespace=True, skip_comments=True)
            body = process_rules(inner, indent + "  ")
            if body:
                pre = tinycss2.serialize(rule.prelude).strip()
                out.append(f"{indent}@{rule.at_keyword} {pre}{{\n" + "\n".join(body) + f"\n{indent}}}")
    return out

HEADER = """/* Dark theme · generated from app.css, theme-v40.css, theme-v43.css, theme-v50.css by Tools/gen_dark_theme.py.
   Active only when <html data-theme="dark">. Loaded last; presentation only. */
"""

MANUAL = """
/* ---- Hand-tuned pieces the generator cannot infer ---- */
html[data-theme="dark"]{color-scheme:dark}
html[data-theme="dark"] body{background:var(--canvas);color:var(--ink)}
html[data-theme="dark"] input::placeholder,html[data-theme="dark"] textarea::placeholder{color:#7486a3}
html[data-theme="dark"] img{filter:brightness(.94)}
html[data-theme="dark"] .identity .logo{filter:none}

/* ---- Theme toggle button (colours come from theme tokens) ---- */
.theme-toggle{position:fixed;right:16px;bottom:16px;z-index:50;display:inline-flex;align-items:center;gap:8px;min-height:46px;padding:9px 16px;border-radius:999px;border:1px solid var(--line-strong,#b4c2d8);background:var(--paper,#fff);color:var(--seal-ink,#0b2350);font:600 14px "Segoe UI",system-ui,sans-serif;cursor:pointer;box-shadow:var(--shadow-2,0 2px 10px rgba(0,0,0,.12))}
.theme-toggle:hover:not(:disabled){background:var(--seal-soft,#e6eefb);color:var(--seal-ink,#0b2350)}
.theme-toggle svg{width:18px;height:18px;flex:none}
.theme-toggle .icon-sun{display:none}
html[data-theme="dark"] .theme-toggle .icon-sun{display:block}
html[data-theme="dark"] .theme-toggle .icon-moon{display:none}
@media(max-width:600px){.theme-toggle{right:12px;bottom:12px;padding:9px 12px}.theme-toggle .theme-label{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0)}}
@media print{.theme-toggle{display:none}}
"""

def main(root, out_path):
    parts = [HEADER]
    for name in ("app.css", "theme-v40.css", "theme-v43.css", "theme-v50.css"):
        src = open(os.path.join(root, name), encoding="utf-8").read()
        rules = tinycss2.parse_stylesheet(src, skip_whitespace=True, skip_comments=True)
        body = process_rules(rules)
        parts.append(f"/* from {name} */\n" + "\n".join(body) + "\n")
    parts.append(MANUAL)
    open(out_path, "w", encoding="utf-8", newline="\n").write("\n".join(parts))

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
