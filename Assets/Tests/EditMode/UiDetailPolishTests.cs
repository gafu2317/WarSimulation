using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class UiDetailPolishTests
{
    private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase(UiOrnamentGraphic.OrnamentShape.FacetedDiamond, false)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.FacetedDiamond, true)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.FourPointStar, false)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.FourPointStar, true)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.MagicCrystal, false)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.MagicCrystal, true)]
    [TestCase(UiOrnamentGraphic.OrnamentShape.Chevron, false)]
    public void UiOrnamentGraphic_GeneratesGeometryForEveryShape(
        UiOrnamentGraphic.OrnamentShape shape,
        bool customOutline)
    {
        var go = new GameObject("Ornament", typeof(RectTransform), typeof(UiOrnamentGraphic));
        try
        {
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(24f, 24f);
            var graphic = go.GetComponent<UiOrnamentGraphic>();
            graphic.Configure(shape, customOutline ? Color.black : null);

            var method = typeof(UiOrnamentGraphic).GetMethod(
                "OnPopulateMesh",
                NonPublicInstance,
                null,
                new[] { typeof(VertexHelper) },
                null);
            Assert.That(method, Is.Not.Null);

            using (var vh = new VertexHelper())
            {
                method.Invoke(graphic, new object[] { vh });
                Assert.That(vh.currentVertCount, Is.GreaterThan(0));
                Assert.That(vh.currentIndexCount, Is.GreaterThan(0));
            }

            rt.sizeDelta = Vector2.zero;
            using (var empty = new VertexHelper())
            {
                method.Invoke(graphic, new object[] { empty });
                Assert.That(empty.currentVertCount, Is.Zero);
            }
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void CombatBattleHudView_IsBlockingModalOpenTracksPauseAndRetreatModals()
    {
        var canvas = new GameObject("HudCanvas", typeof(RectTransform), typeof(Canvas));
        var hudObj = new GameObject("Hud", typeof(RectTransform), typeof(CombatBattleHudView));
        try
        {
            hudObj.transform.SetParent(canvas.transform, false);
            var hud = hudObj.GetComponent<CombatBattleHudView>();
            hud.EnsureBuilt();
            Assert.That(CombatBattleHudView.IsBlockingModalOpen, Is.False);

            hud.SetMenuVisible(true);
            Assert.That(CombatBattleHudView.IsBlockingModalOpen, Is.True);

            hud.SetMenuVisible(false);
            Assert.That(CombatBattleHudView.IsBlockingModalOpen, Is.False);

            hud.ConfirmRetreat(null);
            Assert.That(CombatBattleHudView.IsBlockingModalOpen, Is.True);

            typeof(CombatBattleHudView)
                .GetMethod("CancelRetreatConfirm", NonPublicInstance)
                ?.Invoke(hud, null);
            Assert.That(CombatBattleHudView.IsBlockingModalOpen, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void UiScrollEdgeFade_HorizontalScrollShowsLeftAndRightEdgesByPosition()
    {
        var scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        try
        {
            var scrollRectTransform = scrollObj.GetComponent<RectTransform>();
            scrollRectTransform.sizeDelta = new Vector2(200f, 60f);

            var viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            var viewport = viewportObj.GetComponent<RectTransform>();
            viewport.SetParent(scrollRectTransform, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;

            var contentObj = new GameObject("Content", typeof(RectTransform));
            var content = contentObj.GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0f, 0.5f);
            content.anchorMax = new Vector2(0f, 0.5f);
            content.pivot = new Vector2(0f, 0.5f);
            content.sizeDelta = new Vector2(600f, 60f);

            var scroll = scrollObj.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = true;
            scroll.vertical = false;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRectTransform);

            var fade = UiScrollEdgeFade.Attach(scroll, Color.black);
            var updateOpacity = typeof(UiScrollEdgeFade).GetMethod("UpdateOpacity", NonPublicInstance);
            Assert.That(viewport.Find("TopEdgeFade"), Is.Null);
            Assert.That(viewport.Find("BottomEdgeFade"), Is.Null);

            var left = viewport.Find("LeftEdgeFade")?.GetComponent<RawImage>();
            var right = viewport.Find("RightEdgeFade")?.GetComponent<RawImage>();
            Assert.That(left, Is.Not.Null);
            Assert.That(right, Is.Not.Null);

            scroll.horizontalNormalizedPosition = 0f;
            updateOpacity?.Invoke(fade, null);
            Assert.That(left.color.a, Is.LessThan(0.05f));
            Assert.That(right.color.a, Is.GreaterThan(0.5f));

            scroll.horizontalNormalizedPosition = 1f;
            updateOpacity?.Invoke(fade, null);
            Assert.That(left.color.a, Is.GreaterThan(0.5f));
            Assert.That(right.color.a, Is.LessThan(0.05f));
        }
        finally
        {
            Object.DestroyImmediate(scrollObj);
        }
    }

    [Test]
    public void CountryPopIn_TrimLinesStretchWithCardSize()
    {
        var window = new GameObject("Window", typeof(RectTransform));
        var cardObj = new GameObject("Card", typeof(RectTransform));
        try
        {
            var card = cardObj.GetComponent<RectTransform>();
            card.SetParent(window.transform, false);
            card.sizeDelta = Vector2.zero;

            CountryPopIn.Attach(window, card, null, addTrim: true);
            card.sizeDelta = new Vector2(1280f, 880f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);

            var trim = card.Find("Trim") as RectTransform;
            Assert.That(trim, Is.Not.Null);
            Assert.That(trim.rect.width, Is.EqualTo(1248f).Within(0.5f));
            Assert.That(trim.Find("Gem")?.GetComponent<UiOrnamentGraphic>(), Is.Not.Null);

            int lines = 0;
            for (int i = 0; i < trim.childCount; i++)
            {
                if (trim.GetChild(i).name != "Line") continue;
                lines++;
                Assert.That(((RectTransform)trim.GetChild(i)).rect.width, Is.GreaterThan(500f));
            }
            Assert.That(lines, Is.EqualTo(2));
        }
        finally
        {
            Object.DestroyImmediate(window);
        }
    }
}
