from pathlib import Path
import math

import cv2
import numpy as np
from PIL import GifImagePlugin, Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets"
OUT = ROOT / "dist"
WIDTH, HEIGHT = 400, 440
FOOT_X, FLOOR = 196.0, 423.0
FIGURE_HEIGHT = 362.0
SCALE = FIGURE_HEIGHT / 608
TAU = 2 * math.pi
GRID_Y, GRID_X = np.mgrid[:HEIGHT, :WIDTH].astype(np.float32)
LEVEL = np.clip((FLOOR - GRID_Y) / FIGURE_HEIGHT, 0, 1.05)


def smooth(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def bump(x, center, width):
    return np.exp(-np.square((x - center) / width))


def clean_tile(raw):
    tile = raw.copy()
    alpha = tile[:, :, 3]
    _, labels, stats, _ = cv2.connectedComponentsWithStats((alpha > 24).astype(np.uint8))
    main = 1 + np.argmax(stats[1:, cv2.CC_STAT_AREA])
    silhouette = cv2.dilate((labels == main).astype(np.uint8), np.ones((5, 5), np.uint8))
    alpha[:] = np.where(alpha <= 5, 0, np.where(alpha >= 248, 255, alpha)) * silhouette
    return tile


def premultiply(rgba):
    result = rgba.copy()
    result[:, :, :3] = ((result[:, :, :3].astype(np.uint16) * rgba[:, :, 3:4] + 127) // 255).astype(np.uint8)
    return result


def unpremultiply(rgba):
    result = rgba.copy()
    alpha = result[:, :, 3:4].astype(np.uint16)
    color = (result[:, :, :3].astype(np.uint16) * 255 + alpha // 2) // np.maximum(alpha, 1)
    result[:, :, :3] = np.minimum(color, 255).astype(np.uint8)
    return result


def prepare_poses():
    sheet = np.asarray(Image.open(ROOT / "art" / "pose-sheet.png").convert("RGBA"))
    h, w = sheet.shape[:2]
    tiles = [clean_tile(sheet[row*h//2:(row+1)*h//2, col*w//2:(col+1)*w//2])
             for row in (0, 1) for col in (0, 1)]
    # The closed-eye drawing shares the idle registration. Keep its eye region
    # only so the lines of the beret, dress and feet stay fixed during a blink.
    yy, xx = np.mgrid[:h//2, :w//2]
    eye_mask = np.maximum(bump(xx, 261, 37) * bump(yy, 208, 29),
                          bump(xx, 371, 35) * bump(yy, 201, 30))
    eye_mask = smooth((eye_mask - 0.11) / 0.22)[:, :, None]
    tiles[1] = np.rint(tiles[0] * (1-eye_mask) + tiles[1] * eye_mask).astype(np.uint8)
    # The new sheets follow the same four-cell layout as the original.
    extra_sheet = np.asarray(Image.open(ROOT / "art" / "extra-poses.png").convert("RGBA"))
    walk_sheet = np.asarray(Image.open(ROOT / "art" / "walk-cycle.png").convert("RGBA"))
    extras = [clean_tile(extra_sheet[row*h//2:(row+1)*h//2, col*w//2:(col+1)*w//2])
              for row, col in ((0, 0), (0, 1), (1, 0))]
    walk = [clean_tile(walk_sheet[row*h//2:(row+1)*h//2, col*w//2:(col+1)*w//2])
            for row in (0, 1) for col in (0, 1)]
    tiles += extras + walk
    anchors = [314, 314, 319, 316, 314, 305, 304, 330, 304, 330, 304]
    prepared = []
    for tile, ankle in zip(tiles, anchors):
        # Downsample premultiplied colors to keep the transparent edge clean.
        size = (round(tile.shape[1]*SCALE), round(tile.shape[0]*SCALE))
        small = cv2.resize(premultiply(tile), size, interpolation=cv2.INTER_AREA)
        canvas = np.zeros((HEIGHT, WIDTH, 4), np.uint8)
        x, y = round(FOOT_X-ankle*SCALE), round(FLOOR-614*SCALE)
        left, top = max(0, x), max(0, y)
        right, bottom = min(WIDTH, x+size[0]), min(HEIGHT, y+size[1])
        canvas[top:bottom, left:right] = small[top-y:bottom-y, left-x:right-x]
        prepared.append(canvas)
    make_icon(tiles[0])
    return prepared


def make_icon(tile):
    size = 512
    yy, xx = np.mgrid[:size, :size]
    dist = np.hypot(xx-255.5, yy-255.5)
    bg = np.empty((size, size, 4), np.uint8)
    bg[:] = (119, 51, 69, 255)
    bg[dist < 243] = (255, 245, 215, 255)
    bg[dist < 235] = (199, 227, 209, 255)
    bust = Image.fromarray(tile).crop((99, -23, 526, 404)).resize((size, size), Image.Resampling.LANCZOS)
    img = Image.alpha_composite(Image.fromarray(bg), bust)
    img.putalpha(Image.fromarray(np.clip((251.5 - dist)*255, 0, 255).astype(np.uint8)))
    img.save(ASSETS / "berry.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])


# Soft local offsets let the curls lag behind the torso, and leave the soles
# planted. The greeting's palm rotates around the wrist of the waving drawing.
CURL_L = bump(GRID_X, 90, 42) * bump(GRID_Y, 204, 51)
CURL_R = bump(GRID_X, 303, 40) * bump(GRID_Y, 203, 49)
HEM = bump(GRID_Y, 330, 30) * np.clip(abs(GRID_X-FOOT_X) / 66, 0, 1)
HAND_X, HAND_Y = 242.0, 216.0
HAND = bump(GRID_X, 258, 27) * bump(GRID_Y, 188, 32)


def animate(poses, kind, index, count):
    t = index / count
    phase = TAU * t
    if kind == "idle":
        pose = 1 if index in (34, 35) else 0
        stretch = 0.0085 * math.sin(phase)
        lean = 2.5 * math.sin(phase)
        curl = 2.75 * math.sin(phase+0.7) + 0.65 * math.sin(phase*2-0.8)
        hop = 0.0
        hand_angle = 0.0
    elif kind == "hello":
        pose = 0 if t < 0.07 or t > 0.925 else 2
        anticipation = math.exp(-((t-0.066)/0.059)**2)
        landing = math.exp(-((t-0.65)/0.071)**2)
        hop = 22 * math.sin(math.pi*np.clip((t-0.09)/0.55, 0, 1))**1.35
        stretch = 0.014 * hop/22 - 0.033 * anticipation - 0.018*landing
        lean = -3.8 * math.sin(math.pi*t) + 1.2 * math.sin(3*phase)
        curl = 5.2 * math.sin(2*phase-0.4) * math.sin(math.pi*t)
        hand_angle = 0.32 * math.sin(3*phase-0.8) * math.sin(math.pi*t)
    elif kind == "sleep":
        pose = 3
        stretch = 0.012 * math.sin(phase)
        lean = -2.6 * math.sin(phase)
        curl = 2.1 * math.sin(phase+0.6)
        hop = hand_angle = 0.0
    elif kind == "love":
        pose = 4
        stretch = 0.011 * math.sin(2*phase)
        lean = 5.0 * math.sin(phase)
        curl = 3.4 * math.sin(phase+0.5)
        hop = hand_angle = 0.0
    elif kind == "dance":
        pose = 5
        hop = 13 * math.sin(2*phase)**2
        stretch = 0.014 * math.sin(2*phase) - 0.012 * math.cos(4*phase)
        lean = 10 * math.sin(phase) + 2 * math.sin(2*phase)
        curl = 5.5 * math.sin(phase-0.8)
        hand_angle = 0.0
    elif kind == "lift":
        pose = 6
        stretch = 0.008 * math.sin(phase)
        lean = 5 * math.sin(phase)
        curl = 2.5 * math.sin(phase-0.5)
        hop = 3 * math.sin(phase)
        hand_angle = 0.0
    elif kind == "walk":
        step = t * 4
        pose = 7 + int(step)
        stretch = 0.004 * math.sin(2*phase)
        lean = 1.5 * math.sin(phase)
        curl = 1.8 * math.sin(phase-0.4)
        hop = 3 * math.sin(2*phase)**2
        hand_angle = 0.0
    else:
        raise ValueError("Unknown animation: " + kind)

    side = lean * LEVEL**1.65 + curl * (CURL_L-CURL_R) + 0.58*curl*HEM
    rise = hop + (FLOOR-GRID_Y)*stretch + 0.54*curl*(CURL_L+CURL_R)
    if hand_angle:
        side = side - (GRID_Y-HAND_Y)*hand_angle*HAND
        rise = rise - (GRID_X-HAND_X)*hand_angle*HAND
    source = poses[pose]
    if kind == "walk":
        # Blend at the change of step rather than snapping between drawings.
        blend = smooth(((step % 1)-0.66)/0.34)
        next_pose = poses[7+(int(step)+1)%4]
        source = cv2.addWeighted(source, 1-blend, next_pose, blend, 0)
    elif kind in ("love", "dance"):
        # Short transitions retain the original idle silhouette at both ends.
        transition = min(smooth(t/0.1), smooth((1-t)/0.1))
        source = cv2.addWeighted(poses[0], 1-transition, source, transition, 0)
    warped = cv2.remap(source, (GRID_X-side).astype(np.float32),
                       (GRID_Y+rise).astype(np.float32), cv2.INTER_LINEAR,
                       borderMode=cv2.BORDER_CONSTANT)
    image = Image.fromarray(unpremultiply(warped))
    if kind in ("hello", "sleep", "love", "dance", "lift"):
        image = add_marks(image, t, kind)
    return image


HEART = [(16*math.sin(q)**3, -(13*math.cos(q)-5*math.cos(2*q)-2*math.cos(3*q)-math.cos(4*q)))
         for q in np.linspace(0, TAU, 60)]


def add_marks(image, t, kind):
    # Draw the small moving accents at 3x and composite their antialias.
    supersample = 3
    layer = Image.new("RGBA", (WIDTH*supersample, HEIGHT*supersample))
    pen = ImageDraw.Draw(layer)

    def xy(x, y):
        return (round(x*supersample), round(y*supersample))

    def floating_heart(u, start_x, start_y, drift, travel, radius):
        if not 0 < u < 1:
            return
        life = min(smooth(u/0.19), smooth((1-u)/0.22))
        x = start_x + drift*u + 3.5*math.sin(u*math.pi)
        y = start_y - travel*u
        r = radius * life
        points = [xy(x+a*r/16, y+b*r/16) for a, b in HEART]
        pen.polygon(points, fill="#EF7992", outline="#813748", width=max(1, round(1.4*supersample*life)))
        pen.line([xy(x-r*.64,y-r*.24),xy(x-r*.53,y-r*.43),xy(x-r*.35,y-r*.49)],
                 fill="#FFF3DF", width=max(1, round(1.5*supersample*life)))

    def sparkle(u, x, y):
        if not 0 < u < 1:
            return
        r = 7*math.sin(math.pi*u)
        pts = [(0,-r),(.26*r,-.25*r),(.8*r,0),(.26*r,.25*r),(0,r),(-.26*r,.25*r),(-.8*r,0),(-.26*r,-.25*r)]
        pen.polygon([xy(x+dx,y+dy) for dx,dy in pts], fill="#FFE099", outline="#A46A4F", width=2)

    if kind == "hello":
        floating_heart((t-.13)/.60, 310, 172, 40, 88, 14)
        floating_heart((t-.31)/.58, 328, 174, 32, 59, 9)
        sparkle((t-.19)/.47, 61, 185)
        sparkle((t-.41)/.44, 355, 99)
    elif kind == "love":
        floating_heart((t-.10)/.68, 312, 174, 28, 90, 13)
        floating_heart((t-.30)/.65, 340, 174, 19, 68, 8)
        sparkle((t-.17)/.55, 65, 170)
    elif kind == "dance":
        sparkle((t-.08)/.55, 63, 160)
        sparkle((t-.32)/.55, 343, 135)
        floating_heart((t-.13)/.69, 316, 179, 23, 75, 9)
    elif kind == "lift":
        sparkle((t+.2)%1, 346, 158)
    elif kind == "sleep":
        for step, amplitude in [(0.0, 9.0), (0.5, 7.3)]:
            u = (t + step) % 1
            life = min(smooth(u/0.21), smooth((1-u)/0.26))
            if life < .08:
                continue
            x = 322 + 33*u + 3*math.sin(TAU*u)
            y = 176 - 67*u
            r = amplitude*life
            stroke = [xy(x-.7*r,y-.5*r),xy(x+.54*r,y-.78*r),
                      xy(x-.35*r,y+.7*r),xy(x+.9*r,y+.42*r)]
            for color, width in [("#675060",3.5),("#E4F2D8",1.7)]:
                pen.line(stroke, fill=color, width=max(1,round(width*supersample*life)),joint="curve")
    layer = layer.resize((WIDTH, HEIGHT), Image.Resampling.LANCZOS)
    return Image.alpha_composite(image, layer)


def make_palette(poses):
    samples = []
    for pose in poses:
        rgba = unpremultiply(pose)
        samples.append(rgba[rgba[:,:,3] >= 120, :3][::3])
    accents = np.array([[239,121,146],[129,55,72],[255,243,223],[255,224,153],
                        [164,106,79],[103,80,96],[228,242,216]], dtype=np.uint8)
    samples.append(np.repeat(accents, 100, axis=0))
    pixels = np.vstack(samples)
    pixels = pixels[:len(pixels)//128*128].reshape((-1,128,3))
    return Image.fromarray(pixels).quantize(255, method=Image.Quantize.MEDIANCUT)


def indexed(image, palette):
    rgb = image.convert("RGB").quantize(palette=palette, dither=Image.Dither.FLOYDSTEINBERG)
    indices = np.minimum(np.asarray(rgb),254) + np.uint8(1)
    indices[np.asarray(image.getchannel("A")) < 120] = 0
    result = Image.frombytes("P", image.size, indices.tobytes())
    result.putpalette([0,0,0] + list(palette.getpalette()[:765]))
    return result


def write_gif(path, frames):
    # Each frame has a full logical canvas. Both Windows GDI+ and ordinary
    # GIF readers can then seek directly and dispose the old silhouette.
    with path.open("wb") as file:
        header, _ = GifImagePlugin.getheader(frames[0][0].copy(), info={"loop":0,"transparency":0,"background":0})
        file.writelines(header)
        for frame, duration in frames:
            file.writelines(GifImagePlugin.getdata(frame,duration=duration,disposal=2,transparency=0))
        file.write(b";")


def main():
    OUT.mkdir(exist_ok=True)
    ASSETS.mkdir(exist_ok=True)
    poses = prepare_poses()
    # Use the original shared palette so the existing GIFs stay reproducible.
    palette = make_palette(poses[:4])
    clips = {}
    for kind, count, timing in [("idle",52,80), ("hello",33,60), ("sleep",46,90),
                                ("love",34,80), ("dance",48,70), ("lift",24,80),
                                ("walk",32,70)]:
        frames = []
        for index in range(count):
            frame = animate(poses,kind,index,count)
            frames.append((indexed(frame,palette),timing))
        clips[kind] = frames
        write_gif(ASSETS / (kind+".gif"),frames)
    preview = (clips["idle"][24:] + clips["hello"] + clips["love"] + clips["dance"] +
               clips["lift"] + clips["walk"] + clips["sleep"] + clips["idle"][:12])
    write_gif(OUT / "Meilin.gif",preview)
    for name in clips:
        print(name, len(clips[name]), (ASSETS / (name+".gif")).stat().st_size)


if __name__ == "__main__":
    main()
