using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class CountryFacilityLayoutTests
{
    private readonly Rect _area = new(0, 0, 600, 400);

    [Test]
    public void NearbyBanners_KeepSeparateClickAreas()
    {
        var first = new Rect(100, 100, 180, 112);
        bool shown = CountryFacilityLayer.TryPlace(_area, new Rect(150, 120, 180, 112),
            new Rect[0], new[] { first }, 1, out Rect second);
        Assert.That(shown, Is.True);
        Assert.That(second.Overlaps(first), Is.False);
        Assert.That(second.x, Is.EqualTo(150));
        Assert.That(second.y, Is.GreaterThan(first.yMax));
    }

    [Test]
    public void BannerBehindFixedHud_IsHidden()
    {
        bool shown = CountryFacilityLayer.TryPlace(_area, new Rect(10, 150, 150, 112),
            new[] { new Rect(0, 100, 200, 300) }, new Rect[0], 0, out _);
        Assert.That(shown, Is.False);
    }

    [Test]
    public void OffscreenBanner_IsHiddenInsteadOfPinnedToTheEdge()
    {
        bool shown = CountryFacilityLayer.TryPlace(_area, new Rect(-30, 100, 150, 112),
            new Rect[0], new Rect[0], 0, out _);
        Assert.That(shown, Is.False);
    }

    [Test]
    public void CrowdedBanners_DoNotOverflowTheScreen()
    {
        var first = new Rect(100, 260, 180, 112);
        bool shown = CountryFacilityLayer.TryPlace(_area, first, new Rect[0], new[] { first }, 1, out _);
        Assert.That(shown, Is.False);
    }

    [Test]
    public void FacilityLevel_ShowsOnlyThatLevelsBuildingOrTheConstructionSite()
    {
        var root = new GameObject("School");
        var site = new GameObject("Construction site");
        var levels = new[] { new GameObject("Lv1"), new GameObject("Lv2"), new GameObject("Lv3") };
        var target = new CountryFacilityTarget { building = root.transform, levels = levels, site = site,
            levelAnchors = new[] { Vector3.up, Vector3.up * 2, Vector3.up * 3 } };
        try
        {
            target.Show(2);
            Assert.That(levels.Select(level => level.activeSelf), Is.EqualTo(new[] { false, true, false }));
            Assert.That(target.Anchor, Is.EqualTo(Vector3.up * 2));
            Assert.That(site.activeSelf, Is.False);
            target.Show(0);
            Assert.That(root.activeSelf, Is.False);
            Assert.That(levels.Any(level => level.activeSelf), Is.False);
            Assert.That(site.activeSelf, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(site);
            foreach (var level in levels) Object.DestroyImmediate(level);
        }
    }
}
