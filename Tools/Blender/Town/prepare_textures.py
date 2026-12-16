"""画像生成の原本を保存したまま、共用PNGを規格化する。"""
import json
import shutil
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode=True
from specs import EXPORT, REVIEW, SOURCE


def prepare():
    REVIEW.mkdir(parents=True,exist_ok=True)
    records = []
    for entry in json.loads((SOURCE / 'Textures/GenerationPrompts.json').read_text()):
        name = entry['name']
        src = SOURCE / f'Textures/{name}Source.png'
        image = Image.open(src).convert('RGB').resize((1024, 1024), Image.Resampling.LANCZOS)
        pixels = np.asarray(image, dtype=np.float32).copy()
        # 生成器の端の誤差だけを直し、縦横の模様や描画内容は変えない。
        band = 16
        for axis in (0, 1):
            a = np.swapaxes(pixels, 0, axis)
            for i in range(band):
                weight = (1 - i / band) ** 2
                first, last = a[i].copy(), a[-1-i].copy()
                average = (first + last) / 2
                a[i] = first * (1-weight) + average * weight
                a[-1-i] = last * (1-weight) + average * weight
        output = SOURCE / f'Textures/{name}.png'
        data=np.rint(pixels).clip(0,255).astype('uint8')
        difference=max(int(np.abs(data[0].astype(int)-data[-1]).max()),
                       int(np.abs(data[:,0].astype(int)-data[:,-1]).max()))
        assert difference==0, name+'の繰り返し境界が一致しない'
        out = Image.fromarray(data)
        out.save(output)
        target = EXPORT / 'Textures' / output.name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(output, target)
        records.append(dict(name=name, size=[1024, 1024], edge_difference=difference))
        if name in ('MainPavers', 'AlleyPavers', 'ClayRoof', 'HoneyRoof', 'NightRoof'):
            tiled = Image.new('RGB', (2048, 2048))
            for x in (0, 1024):
                for y in (0, 1024):
                    tiled.paste(out, (x, y))
            tiled.resize((1024, 1024)).save(REVIEW / f'{name}Repeat.png')
    (SOURCE / 'Textures/TextureProcessing.json').write_text(json.dumps(records, indent=2))


if __name__ == '__main__':
    prepare()
