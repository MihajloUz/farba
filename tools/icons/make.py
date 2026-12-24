"""Writes the color icons of the interface. Each one is drawn by hand on a 16 by 16 square.

A shape is (path, fill, stroke, width, dash). "ink" follows the theme's text color.
"""
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / "src/Palitra.App/Assets/icons"
BLUE, SKY, DEEP = "#3C7FBD", "#C3E4FA", "#2A5F94"
STEEL, PALE, SHADE = "#5C6670", "#F4F7FA", "#A9B4BE"
ORANGE, SAND, RED, GREEN, PURPLE = "#E88B2D", "#F8D59A", "#CC4B4B", "#4B9B57", "#7E57B5"


def s(path, fill="none", stroke="none", width=1, dash=None):
    return path, fill, stroke, width, dash


def rect(x, y, w, h):
    return f"M{x},{y}h{w}v{h}h{-w}Z"


def oval(cx, cy, rx, ry=None):
    ry = ry or rx
    return f"M{cx-rx},{cy}a{rx},{ry} 0 1 0 {2*rx},0a{rx},{ry} 0 1 0 {-2*rx},0Z"


def page(x=2.5, y=1.5, w=9, h=12, fold=3):
    return s(f"M{x},{y}h{w-fold}l{fold},{fold}v{h-fold}h{-w}Z", PALE, STEEL)


def plus(x, y, color=GREEN, size=2.5):
    return s(f"M{x-size},{y}h{2*size}M{x},{y-size}v{2*size}", stroke=color, width=1.8)


def cross(x, y, color=RED, size=2):
    return s(f"M{x-size},{y-size}l{2*size},{2*size}M{x+size},{y-size}l{-2*size},{2*size}", stroke=color, width=1.6)


FOUR = "M12,8.2v6.6M8.7,11.5h6.6M12,7.6l-1.2,1.4h2.4ZM12,15.4l-1.2,-1.4h2.4ZM8.1,11.5l1.4,-1.2v2.4ZM15.9,11.5l-1.4,-1.2v2.4Z"
ARROW = "M2,1.5L2,12.2L4.7,9.7L9.6,9.4Z"
LENS = [s("M10.3,10.3L14.2,14.2", stroke=STEEL, width=2.4), s(oval(6.7, 6.7, 5), SKY, DEEP, 1.3)]
LAYER = s(rect(2.5, 2.5, 9, 9), "#8FC3EA", BLUE)


def modes(a, b, both):
    first, second = rect(1.5, 1.5, 9, 9), rect(5.5, 5.5, 9, 9)
    left = "M1.5,1.5h9v4h-5v5h-4Z"
    right = "M10.5,5.5h4v9h-9v-4h5Z"
    out = []
    if a: out.append(s(left, "#8FC3EA"))
    if b: out.append(s(right, "#8FC3EA"))
    if both: out.append(s(rect(5.5, 5.5, 5, 5), "#8FC3EA"))
    return out + [s(first, stroke=BLUE), s(second, stroke=BLUE)]


ICONS = {
    # Tools
    "select-rectangle": [s(rect(1.5, 2.5, 13, 11), SKY, BLUE, 1, "2 1")],
    "select-ellipse": [s(oval(8, 8, 6.2), SKY, BLUE, 1.1)],
    "select-lasso": [s("M4.6,10.4C1.2,9 1,4.6 5.2,2.8C9.6,1 14.8,2.6 14.6,6C14.4,9.4 9.4,11.2 5.6,10.4", SKY, BLUE, 1.2),
                     s("M5.4,10.2c1.4,.6 1,2.2 -.4,2.2s-1.6,-1.8 .2,-2.2M4.6,12.4c0,1.2 -.8,2 -2.2,2.4", stroke=BLUE, width=1.2)],
    "magic-wand": [s("M6.6,6.6L14,14", stroke="#3F464D", width=2.4), s("M5.6,5.6L7,7", stroke="#D8DEE3", width=2.4),
                   s("M4,.8v2.2M.8,4h2.2M8.6,1.6L7.2,3M1.6,8.6L3,7.2M1.6,1.6L2.6,2.6", stroke=ORANGE, width=1.3)],
    "move-pixels": [s(ARROW, BLUE, DEEP, .8), s(FOUR, "ink", "ink", .9)],
    "move-selection": [s(ARROW, "#FFFFFF", BLUE, 1), s(FOUR, "ink", "ink", .9)],
    "zoom": LENS + [s("M4.2,6.7h5M6.7,4.2v5", stroke=DEEP, width=1.6)],
    "pan": [s("M4.6,14.5C3.4,12.6 1.6,10.6 1.3,9.2C1.2,8.2 2.4,7.9 3.2,8.8L4.4,10V3.6C4.4,2.3 6.1,2.3 6.1,3.6V2.4C6.1,1.1 7.9,1.1 7.9,2.4V3C7.9,1.8 9.7,1.8 9.7,3V4.2C9.7,3.1 11.4,3.1 11.4,4.3V10.4C11.4,12.2 10.8,13.4 10.2,14.5Z",
              SAND, "#A8672A", 1), s("M6.1,3.6V7.6M7.9,3V7.6M9.7,4.2V7.8", stroke="#A8672A", width=.9)],
    "fill": [s("M2.6,7.6L8,2.2L13.2,7.4L7.8,12.8Z", "#D5DCE2", STEEL, 1.1), s("M3.4,7.6H13L7.8,12.8Z", BLUE),
             s("M8,6.4V1.4C8,.6 6.2,.6 6.2,1.6V4", stroke=STEEL, width=1.1),
             s("M14,9C15.6,11.6 15.4,13.6 14,13.6S12.4,11.6 14,9Z", BLUE)],
    "gradient": [s(rect(2, 3, 2.4, 10), "#3B63C4"), s(rect(4.4, 3, 2.4, 10), "#5F7BD0"), s(rect(6.8, 3, 2.4, 10), "#8A95DB"),
                 s(rect(9.2, 3, 2.4, 10), "#B4B2E6"), s(rect(11.6, 3, 2.4, 10), "#DDD3F2"), s(rect(1.5, 2.5, 13, 11), stroke=STEEL)],
    "brush": [s("M14.6,1.4L8.6,7.4", stroke=BLUE, width=2.6), s("M9.4,6.6L7,9", stroke=SHADE, width=3),
              s("M7.8,9.4C8,12.6 5,14.6 1.4,14.2C3.2,13 2.8,10.6 4.6,8.8C5.8,7.8 7.4,8.2 7.8,9.4Z", "#3F464D")],
    "eraser": [s("M1.6,10.2L9.6,2.2L14.2,6.8L6.2,14.8Z", "#F6B7DC", "#A04C86", 1), s("M1.6,10.2L4.4,7.4L9,12L6.2,14.8Z", "#FFFFFF", "#A04C86", 1)],
    "pencil": [s("M3.4,10.4L11.6,2.2L13.9,4.5L5.7,12.7Z", "#F2A344", "#B96C1C", .8), s("M11.6,2.2l1,-1l2.3,2.3l-1,1Z", "#E77C93"),
               s("M3.4,10.4L5.7,12.7L1.6,14.5Z", SAND, "#B96C1C", .6), s("M2.4,12.8l.9,.9l-1.7,.8Z", "#333333")],
    "color-picker": [s("M9.4,6.6L3.4,12.6L2,14", stroke=STEEL, width=3.2), s("M9,7L3.6,12.4", stroke=SKY, width=1.6),
                     s("M7.6,4.6L11.4,8.4", stroke=DEEP, width=2.2), s("M10.4,5.6L13,3", stroke=DEEP, width=4)],
    "clone-stamp": [s("M6.4,8.6C7,6.6 5.4,5.4 5.4,3.6C5.4,.6 10.6,.6 10.6,3.6C10.6,5.4 9,6.6 9.6,8.6Z", "#E9A05B", "#A35A1E", .9),
                    s("M2.5,8.7h11v3.2h-11Z", "#C97A3A", "#8A4A18", .9), s("M2,14.2h12", stroke="#8A4A18", width=1.6)],
    "recolor": [s(oval(5.2, 10.4, 4), "#DD5B4C", "#A33A30", .8), s(oval(11, 5.2, 4), "#4F9ED8", DEEP, .8),
                s("M7,3.4C4.6,2.4 3,3.2 2.6,5.4M1.2,4l1.4,1.9l1.9,-1.4", stroke="ink", width=1.1),
                s("M9.4,13C11.8,13.8 13.4,12.8 13.6,10.8M12.2,12l1.5,-1.8l1.7,1.6", stroke="ink", width=1.1)],
    "text": [s("M2.5,2.5h11v3.2h-1.1c-.2,-1.3 -.8,-1.8 -2.2,-1.8h-1v8c0,1 .4,1.2 1.7,1.3v.8H5.100v-.8c1.300,-.1 1.700,-.3 1.700,-1.300v-8h-1c-1.400,0 -2,.5 -2.200,1.800h-1.100Z", "#737C85")],
    "line": [s("M3.4,2.8C-.6,8 5.6,9.600 5,13.200M5.600,13.200C10.400,14 6.600,4.400 12.600,3.400", stroke=BLUE, width=1.300),
             s(rect(2, 1.4, 2.6, 2.6), "#FFFFFF", BLUE, .9), s(rect(3.8, 12, 2.6, 2.6), "#FFFFFF", BLUE, .9),
             s(rect(11.8, 2, 2.6, 2.6), "#FFFFFF", BLUE, .9)],
    "shapes": [s(rect(1.5, 1.5, 8, 8), "#4C93CF", DEEP), s("M11.400,4.600L15.200,12.500H7.600Z", "#8CCB95", GREEN),
               s(oval(6.6, 11, 3.6), "#A77FD8", PURPLE)],
    # Files and editing
    "new": [page(), plus(11.8, 11.8)],
    "open": [s("M1.500,13.500V3.500H6l1.500,1.800h5.500v2", "#E0A33C", "#A8721C"), s("M1.500,13.500L4,7.300H15.300L12.800,13.500Z", "#F9CE73", "#A8721C")],
    "save": [s("M1.500,1.500H12.500l2,2V14.500H1.500Z", "#8C6BC2", "#5B3F92"), s(rect(4.5, 1.5, 6.5, 4.2), "#EFEAF7", "#5B3F92", .8),
             s(rect(8.4, 2.3, 1.5, 2.6), "#5B3F92"), s(rect(3.7, 8.5, 8.6, 6), "#FFFFFF", "#5B3F92", .8)],
    "cut": [s("M4,1.500L9.800,10.400M12,1.500L6.200,10.400", stroke=STEEL, width=1.500), s(oval(4.4, 12.2, 2), stroke=BLUE, width=1.500),
            s(oval(11.6, 12.2, 2), stroke=BLUE, width=1.500)],
    "copy": [page(1.5, 1.5, 8, 10, 2.5), page(6.5, 4.5, 8, 10, 2.5)],
    "paste": [s(rect(2.5, 2.5, 9, 11.5), "#E3A65A", "#94602A"), s(rect(4.8, 1.2, 4.4, 2.6), "#C6CDD3", STEEL, .8), page(6.5, 6.5, 8, 8, 2.5)],
    "crop": [s("M4.500,.8V11.500H15.200M.8,4.500H11.500V15.200", stroke=STEEL, width=1.700)],
    "deselect": [s(rect(1.5, 1.5, 10, 10), SKY, BLUE, 1, "2 1"), cross(11.8, 11.8)],
    "undo": [s("M4.200,6.700H10C15.400,6.700 15.200,13.500 10,13.500H7.600", stroke=BLUE, width=1.900), s("M6.200,2.500V10.900L1,6.700Z", BLUE)],
    "redo": [s("M11.800,6.700H6C.6,6.700 .8,13.500 6,13.500H8.400", stroke=BLUE, width=1.900), s("M9.800,2.500V10.900L15,6.700Z", BLUE)],
    "grid": [s("M1.500,4.500h13M1.500,8h13M1.500,11.500h13M4.500,1.500v13M8,1.500v13M11.500,1.500v13", stroke="ink", width=1)],
    "add": [LAYER, plus(11.8, 11.8)],
    "delete": [LAYER, cross(11.8, 11.8)],
    "duplicate": [s(rect(1.5, 1.5, 9, 9), "#C3E4FA", BLUE), s(rect(5.5, 5.5, 9, 9), "#5FA6DC", DEEP)],
    "merge": [s(rect(1.5, 1.5, 13, 4), "#C3E4FA", BLUE), s(rect(1.5, 11, 13, 3.5), "#5FA6DC", DEEP), s("M8,5v2.500M5.400,7.200H10.600L8,10.300Z", "ink", "ink", .8)],
    "up": [s(rect(1.5, 5.5, 9, 9), "#8FC3EA", BLUE), s("M12,1L15.400,5H13V10H11V5H8.600Z", GREEN, "#2F6E3A", .6)],
    "down": [s(rect(1.5, 1.5, 9, 9), "#8FC3EA", BLUE), s("M12,15L15.400,11H13V6H11V11H8.600Z", GREEN, "#2F6E3A", .6)],
    "properties": [s("M3,13L8.800,7.200", stroke=BLUE, width=3), s("M14.600,4.200a4,4 0 1 1 -2.900,-2.900L9.800,3.600l.4,2l2,.4Z", BLUE)],
    "close": [s("M4,4L12,12M12,4L4,12", stroke="ink", width=1.800)],
    "swap": [s("M4.500,5H13M11,2.500L13.600,5L11,7.500M11.500,11H3M5,8.500L2.400,11L5,13.500", stroke=BLUE, width=1.500)],
    # Window buttons and toggles
    "tools-window": [s("M7,7.600L13.200,14", stroke="#B06A2C", width=2.600), s("M2.200,7.200L7.200,2.200L9.600,2L10,4.400L8.800,5.600L9.200,7L7,9L5.600,8.600L4.600,9.600Z", "#6E7A85", "#3F464D", .7)],
    "history-window": [s(oval(8, 8, 6.4), "#F4F9FD", BLUE, 1.500), s("M8,4v4.200l2.800,1.800", stroke="#30363B", width=1.300)],
    "layers-window": [s("M1.500,10.500L6,7H14.500L10,10.500Z", "#5FA6DC", DEEP, .9), s("M1.500,7.800L6,4.300H14.500L10,7.800Z", "#A9D3F2", BLUE, .9), s("M1.500,5L6,1.500H14.500L10,5Z", "#FFFFFF", BLUE, .9)],
    "colors-window": [s("M8,8V1.500A6.500,6.500 0 0 1 13.600,4.750Z", "#F2B43C"), s("M8,8L13.600,4.750A6.500,6.500 0 0 1 13.600,11.250Z", "#E0564A"),
                      s("M8,8L13.600,11.250A6.500,6.500 0 0 1 8,14.500Z", "#B04FC0"), s("M8,8V14.500A6.500,6.500 0 0 1 2.400,11.250Z", "#4A66D0"),
                      s("M8,8L2.400,11.250A6.500,6.500 0 0 1 2.400,4.750Z", "#3FAFC8"), s("M8,8L2.400,4.750A6.500,6.500 0 0 1 8,1.500Z", "#62B95C")],
    "settings": [s("M8,.8V3.200M8,12.800V15.200M.8,8H3.200M12.800,8H15.200M2.900,2.900L4.600,4.600M11.400,11.400L13.100,13.100M13.100,2.900L11.400,4.600M4.600,11.400L2.900,13.100", stroke="#6E7A85", width=2.200),
                 s(oval(8, 8, 3.9), stroke="#6E7A85", width=2.200)],
    "help": [s(oval(8, 8, 6.8), "#2F78C4"), s("M5.900,6.200C5.900,3.300 10.200,3.500 10.200,6.100C10.200,7.700 8.100,7.800 8.100,9.600M8.100,11.300v1.300", stroke="#FFFFFF", width=1.600)],
    "minimize": [s("M3,8.500H13", stroke="ink")],
    "maximize": [s(rect(3.5, 3.5, 9, 9), stroke="ink")],
    "exit": [s("M3.500,3.500L12.500,12.500M12.500,3.500L3.500,12.500", stroke="ink", width=1.100)],
    # Status bar
    "size": [page(5.5, 4.5, 8, 10, 2.5), s("M1.500,5V14M0,6.800L1.500,4.800L3,6.800M0,12.500L1.500,14.500L3,12.500M5.500,1.500H13.500M7,0L5,1.500L7,3M12,0L14,1.500L12,3", stroke=BLUE, width=1)],
    "position": [page(5.5, 4.5, 8, 10, 2.5), s("M4,.5V7.500M.5,4H7.500", stroke=BLUE, width=1.100)],
    "fit": [s(rect(3.5, 4.5, 9, 7), "#8FC3EA", DEEP), s("M1,4.500V1.500H4M12,1.500H15V4.500M15,11.500V14.500H12M4,14.500H1V11.500", stroke=BLUE, width=1.300)],
    "zoom-in": LENS + [s("M4.200,6.700h5M6.700,4.200v5", stroke=DEEP, width=1.400)],
    "zoom-out": LENS + [s("M4.200,6.700h5", stroke=DEEP, width=1.400)],
    # Tool options
    "check": [s("M2.500,8.500L6.300,12.300L13.500,3.800", stroke="#7B858E", width=2.200)],
    "antialias": [s("M5,1.800H11L14.200,5V11L11,14.200H5L1.800,11V5Z", stroke=SHADE, width=1), s(oval(8, 8, 6), "#A9D3F2", BLUE, 1.200)],
    "smooth-path": [s("M2,13L5.500,4L10,11L14,3", stroke=SHADE, width=1), s("M2,13C4,1 7,3 8.500,8S12.500,12 14,3", stroke=BLUE, width=1.700)],
    "pressure": [s("M13.800,1.400L6.500,8.700", stroke="#3F464D", width=2.600), s("M6.900,8.300L4.800,10.400", stroke=SHADE, width=1.800),
                 s("M1.500,13.800C5,11.800 9,12.400 14.500,14.600C9,14.900 5,14.800 1.500,13.800Z", BLUE)],
    "blend": [s("M6,1.500V6L2,13C1.600,14 2,14.500 3,14.500H13C14,14.500 14.400,14 14,13L10,6V1.500", PALE, STEEL, 1), s("M4.600,9.500H11.400L13.400,13.200C13.600,13.700 13.400,14 13,14H3C2.600,14 2.400,13.700 2.600,13.200Z", BLUE), s("M5,1.500H11", stroke=STEEL, width=1.400)],
    "bold": [s("M4,2.500H8.600C11.800,2.500 11.800,7.500 8.600,7.500H4ZM4,7.500H9.200C12.800,7.500 12.800,13.500 9.200,13.500H4Z", stroke="ink", width=2)],
    "italic": [s("M7,2.500H12M4,13.500H9M9.500,2.500L6.500,13.500", stroke="ink", width=1.300)],
    "underline": [s("M4,1.500V7.500C4,12.300 12,12.300 12,7.500V1.500M3,14.500H13", stroke="ink", width=1.300)],
    "strikeout": [s("M12,4.300C11,1.600 4.500,1.700 4.500,4.800C4.500,8.200 12,7.200 12,10.800C12,14.400 4.800,14.300 4,11.300M1.500,8H14.500", stroke="ink", width=1.200)],
    "align-left": [s("M1.500,3H14.500M1.500,6.300H9.500M1.500,9.600H14.500M1.500,13H9.500", stroke="ink", width=1.200)],
    "align-center": [s("M1.500,3H14.500M4,6.300H12M1.500,9.600H14.500M4,13H12", stroke="ink", width=1.200)],
    "align-right": [s("M1.500,3H14.500M6.500,6.300H14.500M1.500,9.600H14.500M6.500,13H14.500", stroke="ink", width=1.200)],
    "mode-replace": [s(rect(2.5, 2.5, 11, 11), "#8FC3EA", BLUE)],
    "mode-add": modes(True, True, True),
    "mode-subtract": modes(True, False, False),
    "mode-intersect": modes(False, False, True),
    "mode-xor": modes(True, True, False),
    "minus": [s(rect(3.5, 3.5, 9, 9), "none", "ink", 1), s("M5.500,8H10.500", stroke=BLUE, width=1.400)],
    "plus": [s(rect(3.5, 3.5, 9, 9), "none", "ink", 1), s("M5.500,8H10.500M8,5.500V10.500", stroke=BLUE, width=1.400)],
}

if __name__ == "__main__":
    for old in OUT.glob("*.svg"):
        if old.stem not in ICONS:
            print("no drawing for", old.name)
    for name, shapes in ICONS.items():
        rows = []
        for path, fill, stroke, width, dash in shapes:
            row = f'  <path d="{path}" fill="{fill}" stroke="{stroke}" stroke-width="{width}"'
            if dash:
                row += f' stroke-dasharray="{dash}"'
            rows.append((row + "/>").replace('"ink"', '"currentColor"'))
        text = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16" stroke-linejoin="round">\n'
        (OUT / f"{name}.svg").write_text(text + "\n".join(rows) + "\n</svg>\n")
    print(len(ICONS), "icons")
