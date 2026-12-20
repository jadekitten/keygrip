"""Draw KeyGrip's app icon and write multi-resolution .ico and .png assets."""

from pathlib import Path

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "KeyGrip.App" / "Assets"
ASSETS.mkdir(parents=True, exist_ok=True)

SCALE = 4
SIZE = 256 * SCALE


def s(value: float) -> int:
    return int(round(value * SCALE))


def main() -> None:
    icon = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(icon)

    # Rounded lime tile.
    draw.rounded_rectangle((s(8), s(8), s(248), s(248)), radius=s(55), fill=(199, 244, 100, 255))
    # Subtle top-left light edge, kept inside the tile silhouette.
    draw.arc((s(14), s(14), s(242), s(242)), 188, 252, fill=(229, 255, 157, 170), width=s(4))

    ink = (14, 23, 30, 255)
    # Gamepad body, shoulder bar and two rounded grips.
    draw.rounded_rectangle((s(42), s(80), s(214), s(165)), radius=s(42), fill=ink)
    draw.ellipse((s(31), s(107), s(110), s(208)), fill=ink)
    draw.ellipse((s(146), s(107), s(225), s(208)), fill=ink)

    lime = (199, 244, 100, 255)
    # D-pad on the left.
    draw.rounded_rectangle((s(62), s(112), s(103), s(125)), radius=s(5), fill=lime)
    draw.rounded_rectangle((s(76), s(98), s(89), s(139)), radius=s(5), fill=lime)

    # Four face buttons on the right.
    for cx, cy in ((169, 104), (188, 123), (150, 123), (169, 142)):
        draw.ellipse((s(cx - 9), s(cy - 9), s(cx + 9), s(cy + 9)), fill=lime)

    # Two small menu marks in the centre.
    draw.rounded_rectangle((s(115), s(107), s(122), s(117)), radius=s(3), fill=lime)
    draw.rounded_rectangle((s(132), s(107), s(139), s(117)), radius=s(3), fill=lime)

    png_256 = icon.resize((256, 256), Image.Resampling.LANCZOS)
    png_256.save(ASSETS / "AppIcon.png")
    icon.save(
        ASSETS / "AppIcon.ico",
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print(f"Wrote {ASSETS / 'AppIcon.ico'} and {ASSETS / 'AppIcon.png'}")


if __name__ == "__main__":
    main()
