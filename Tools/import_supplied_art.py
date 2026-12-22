"""Import the two team archives without moving gameplay objects or overwriting prior art."""
from io import BytesIO
from pathlib import Path, PurePosixPath
from zipfile import ZipFile
import argparse

from PIL import Image


ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Unity/Assets/Art"
DESIGN = ART / "Supplied"
SOUND = ROOT / "Unity/Assets/Audio/Team"


def entries(path):
    with ZipFile(path) as archive:
        for item in archive.infolist():
            if item.is_dir():
                continue
            name = PurePosixPath(item.filename)
            if not name.is_absolute() and len(name.parts) > 1 and ".." not in name.parts:
                yield PurePosixPath(*name.parts[1:]), archive.read(item)


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)


def split_gif(source, name):
    frames = []
    with Image.open(BytesIO(source)) as gif:
        for index in range(gif.n_frames):
            gif.seek(index)
            frames.append(gif.convert("RGBA"))
    # A single crop per sequence preserves the common origin through each pose.
    if name.startswith("human_"):
        frames = [frame.crop((20, 28, 84, 128)) for frame in frames]
    elif name == "hall_monster_side":
        frames = [frame.crop((16, 40, 432, 192)) for frame in frames]
    else:
        frames = [frame.crop((8, 30, 24, 96)) for frame in frames]
    for index, frame in enumerate(frames):
        buffer = BytesIO()
        frame.save(buffer, "PNG")
        write(DESIGN / "Animation" / name / f"{index + 1:02}.png", buffer.getvalue())


def floor_sample(name, data):
    # Paint the repeatable plain strip with the existing floor's UVs, keeping the
    # clean room plate with its original framing for the wall plan.
    room = int(name.parts[1][:2])
    left, top = {7: (286, 250), 8: (460, 128), 10: (30, 197), 11: (30, 222)}.get(
        room, (28, 169))
    with Image.open(BytesIO(data)) as source:
        tile = source.crop((left, top, left + 32, top + 32)).convert("RGBA")
    buffer = BytesIO()
    tile.save(buffer, "PNG")
    write(DESIGN / "Floors" / f"{room:02}.png", buffer.getvalue())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sound_zip", type=Path)
    parser.add_argument("design_zip", type=Path)
    args = parser.parse_args()
    for name, data in entries(args.sound_zip):
        if name.suffix.lower() == ".mp3":
            write(SOUND / name.name, data)
    for name, data in entries(args.design_zip):
        parts = name.parts
        if parts[0] in {"furniture", "maps"}:
            target = ART.joinpath(*parts)
            if target.exists() and target.read_bytes() != data:
                target = DESIGN.joinpath(*parts)
            write(target, data)
        elif parts[0] == "cafe-map-previews":
            # The matching preview is included once, under its room.
            continue
        elif name.suffix == ".gif":
            split_gif(data, name.stem)
        elif name.suffix == ".png" or name.suffix == ".json":
            write(DESIGN.joinpath(*parts), data)
            if len(parts) == 4 and parts[2] == "background":
                floor_sample(name, data)


if __name__ == "__main__":
    main()
