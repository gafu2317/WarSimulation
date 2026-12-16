from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / 'Art/Town'
EXPORT = ROOT / 'Assets/Models/Kingdom/Town'
REVIEW = ROOT / 'Artifacts/TownSamples'
RECORD = ROOT / 'Records/Town/samples.json'

SPECS = {
    'HouseSmall': dict(kind='住宅', lot=(8, 8), wall=3.4, rise=3.4, wall_material='plaster',roof_material='clay',tris=(2000, 5000)),
    'HouseSmallB': dict(kind='住宅', lot=(8, 8), wall=3.4, rise=3.4, wall_material='ochre',roof_material='bluegray',tris=(2000, 5000)),
    'HouseMedium': dict(kind='住宅', lot=(8, 10), wall=6.2, rise=5.0, wall_material='plaster',roof_material='brown',tris=(2000, 5000)),
    'HouseMediumB': dict(kind='住宅', lot=(8, 10), wall=6.2, rise=5.0, wall_material='ochre',roof_material='bluegray',tris=(2000, 5000)),
    'Tavern': dict(kind='施設', lot=(20, 20), wall=4.4, rise=4.2, tris=(8000, 20000)),
    'Observatory': dict(kind='施設', lot=(20, 20), wall=6.2, rise=5.7, tris=(8000, 20000)),
    'MainStreet': dict(kind='道', lot=(12, 12), width=12, tris=(2, 500)),
    'Alley': dict(kind='道', lot=(4, 8), width=4, tris=(2, 500)),
    'Curb': dict(kind='縁石', lot=(2, 2), tris=(50, 1500)),
    'StreetLamp': dict(kind='小物', lot=(2, 2), height=3.2, tris=(50, 1500)),
    'Bench': dict(kind='小物', lot=(4, 2), seat=0.5, tris=(50, 1500)),
    'Barrel': dict(kind='小物', lot=(2, 2), height=1.0, tris=(50, 1500)),
    'Crate': dict(kind='小物', lot=(2, 2), size=0.8, tris=(50, 1500)),
    'FruitStall': dict(kind='小物', lot=(4, 4), canopy=2.4, tris=(50, 1500)),
    'StreetTree': dict(kind='小物', lot=(4, 4), tris=(50, 1500)),
}
