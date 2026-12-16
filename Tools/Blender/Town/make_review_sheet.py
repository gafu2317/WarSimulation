"""納品する三方向画像を縮小して、目視用の一覧を作る。"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.dont_write_bytecode=True
from specs import REVIEW


def sheet(names,filename,tile=400):
    candidates=[Path('/System/Library/Fonts/ヒラギノ角ゴシック W3.ttc'),
                Path('/System/Library/Fonts/Supplemental/Arial.ttf')]
    font=ImageFont.truetype(str(next(p for p in candidates if p.exists())),20)
    image=Image.new('RGB',(tile*3,len(names)*(tile+32)+38),'#e3e6e4')
    draw=ImageDraw.Draw(image)
    for i,label in enumerate(('正面','斜め45度','真上')):
        draw.text((i*tile+12,8),label,font=font,fill='#27343d')
    for row,name in enumerate(names):
        y=38+row*(tile+32)
        draw.text((12,y+3),name,font=font,fill='#27343d')
        for col,view in enumerate(('Front','Angle','Top')):
            source=Image.open(REVIEW/name/f'{name}{view}.png').convert('RGB')
            source.thumbnail((tile,tile),Image.Resampling.LANCZOS)
            image.paste(source,(col*tile,y+32))
    image.save(REVIEW/filename)


if __name__=='__main__':
    sheet(['HouseSmall','HouseSmallB','HouseMedium','HouseMediumB','Tavern','Observatory'],'BuildingsReview.png')
    sheet(['MainStreet','Alley','Curb'],'RoadsReview.png')
    sheet(['StreetLamp','Bench','Barrel','Crate','FruitStall','StreetTree'],'PropsReview.png',360)
