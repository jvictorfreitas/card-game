using Godot;
using CardGame.Core.Atlas;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>Semantic zoom levels of the Fusion Atlas (Etapa 09C).</summary>
public enum AtlasDetail
{
    /// <summary>Simple dots by level, card → card links, sector names (DEC-ATL-004).</summary>
    Far,
    /// <summary>Art thumbnails, level borders, element markers, recipe nodes and edges.</summary>
    Mid,
    /// <summary>Mid plus name, archetypes, elements and Power.</summary>
    Close,
}

/// <summary>Zoom limits of the Atlas; every value can be changed without touching the drawing code.</summary>
public sealed record AtlasZoomSettings
{
    public float MinZoom { get; init; } = 0.08f;
    public float MaxZoom { get; init; } = 2.5f;

    /// <summary>Below this zoom the map is drawn at the Far level.</summary>
    public float MidFrom { get; init; } = 0.40f;

    /// <summary>From this zoom on the map is drawn at the Close level.</summary>
    public float CloseFrom { get; init; } = 0.90f;

    /// <summary>Factor of one wheel notch or one zoom button press.</summary>
    public float Step { get; init; } = 1.18f;

    public AtlasDetail DetailFor(float zoom) =>
        zoom < MidFrom ? AtlasDetail.Far : zoom < CloseFrom ? AtlasDetail.Mid : AtlasDetail.Close;
}

/// <summary>
/// Draws the Fusion Atlas of one faction with <c>_Draw</c> (one Control, no node per card) and
/// handles the camera: wheel zoom towards the cursor, drag to pan, click to select (Etapa 09C).
/// Nodes keep their layout positions at every zoom level; only how they are drawn changes.
/// Redraws only when the camera, the data or the selection change, never every frame, and draws
/// only what touches the visible rectangle (spatial index). Read-only: it never touches a match.
/// </summary>
public partial class AtlasCanvas : Control
{
    private const float DragThreshold = 5f;
    private const float ClickTolerancePx = 6f;
    private const float CardArtWidth = 52f;   // world units, 2:3 like the art (512×768)
    private const float CardArtHeight = 78f;

    private FusionAtlasGraph? _graph;
    private AtlasLayout? _layout;
    private AtlasSpatialIndex? _index;
    private AtlasView? _view;
    private AtlasHighlight? _highlight;
    private string? _hoveredId;

    private Vector2 _center;
    private float _zoom = 0.2f;
    private bool _cameraReady;
    private Tween? _cameraTween;

    private bool _pressed;
    private bool _dragging;
    private Vector2 _pressPosition;

    public AtlasZoomSettings ZoomSettings { get; set; } = new();

    /// <summary>A card or recipe was clicked (id), or the empty map (null).</summary>
    public event Action<string?>? NodeClicked;

    /// <summary>Text for the hover tooltip of a node.</summary>
    public Func<string, string>? DescribeNode { get; set; }

    public float Zoom => _zoom;
    public Vector2 CameraCenter => _center;
    public AtlasDetail Detail => ZoomSettings.DetailFor(_zoom);

    // ── E2E accessors (Godot-visible types only) ─────────────────────────────

    /// <summary>Where a node is drawn, in canvas-local coordinates.</summary>
    public Vector2 ScreenPositionOf(string id) =>
        _layout is not null && _layout.Contains(id) ? WorldToScreen(_layout.PositionOf(id)) : new Vector2(float.NaN, float.NaN);

    /// <summary>Number of highlighted nodes (cards + recipes); 0 without a selection.</summary>
    public int HighlightedCount => _highlight is null ? 0 : _highlight.CardIds.Count + _highlight.RecipeIds.Count;

    public bool IsHighlighted(string id) => _highlight?.Contains(id) == true;

    /// <summary>Ids drawn in the last frame — for the E2E checks of culling and filters.</summary>
    public int LastDrawnCards { get; private set; }
    public int LastDrawnRecipes { get; private set; }

    public override void _Ready()
    {
        ClipContents = true;
        FocusMode    = FocusModeEnum.Click;
        MouseFilter  = MouseFilterEnum.Stop;
        Resized     += () => { if (!_cameraReady) ResetView(); else QueueRedraw(); };
    }

    // ── Data ──────────────────────────────────────────────────────────────────

    /// <summary>Shows a faction. Keeps the camera (both factions share the same layout shape).</summary>
    public void SetData(FusionAtlasGraph graph, AtlasLayout layout, AtlasSpatialIndex index, AtlasView view)
    {
        _graph  = graph;
        _layout = layout;
        _index  = index;
        _view   = view;
        _hoveredId = null;
        if (!_cameraReady) ResetView();
        QueueRedraw();
    }

    public void SetView(AtlasView view)
    {
        _view = view;
        QueueRedraw();
    }

    public void SetHighlight(AtlasHighlight? highlight)
    {
        _highlight = highlight;
        QueueRedraw();
    }

    // ── Camera ────────────────────────────────────────────────────────────────

    public Vector2 WorldToScreen(AtlasPoint p) => (new Vector2(p.X, p.Y) - _center) * _zoom + Size / 2;

    public AtlasPoint ScreenToWorld(Vector2 s)
    {
        var w = (s - Size / 2) / _zoom + _center;
        return new AtlasPoint(w.X, w.Y);
    }

    /// <summary>The whole faction map fits the canvas (initial view).</summary>
    public void ResetView()
    {
        if (_layout is null || Size.X < 1 || Size.Y < 1) return;
        StopCameraTween();
        // The nodes and the sector names around them.
        var b = _layout.Bounds;
        var reach = Mathf.Max(Mathf.Max(Mathf.Abs(b.X), Mathf.Abs(b.Right)), Mathf.Max(Mathf.Abs(b.Y), Mathf.Abs(b.Bottom)));
        reach = Mathf.Max(reach, SectorLabelRadius + 40);
        var fit = Mathf.Min(Size.X, Size.Y) / (2 * reach) * 0.97f;
        _zoom   = Mathf.Clamp(fit, ZoomSettings.MinZoom, ZoomSettings.MaxZoom);
        _center = Vector2.Zero;
        _cameraReady = true;
        QueueRedraw();
    }

    /// <summary>Zooms by <paramref name="factor"/> keeping the world point under <paramref name="screenAnchor"/> fixed.</summary>
    public void ZoomBy(float factor, Vector2? screenAnchor = null)
    {
        StopCameraTween();
        var anchor = screenAnchor ?? Size / 2;
        var before = ScreenToWorld(anchor);
        _zoom = Mathf.Clamp(_zoom * factor, ZoomSettings.MinZoom, ZoomSettings.MaxZoom);
        _center = new Vector2(before.X, before.Y) - (anchor - Size / 2) / _zoom;
        QueueRedraw();
    }

    public void ZoomIn()  => ZoomBy(ZoomSettings.Step);
    public void ZoomOut() => ZoomBy(1 / ZoomSettings.Step);

    /// <summary>Moves the camera to a node; zooms in to at least the Mid level. Animated unless <paramref name="instant"/>.</summary>
    public void CenterOn(string id, bool instant = false)
    {
        if (_layout is null || !_layout.Contains(id)) return;
        var p = _layout.PositionOf(id);
        var target = new Vector2(p.X, p.Y);
        var targetZoom = Mathf.Max(_zoom, ZoomSettings.MidFrom * 1.6f);
        targetZoom = Mathf.Clamp(targetZoom, ZoomSettings.MinZoom, ZoomSettings.MaxZoom);

        StopCameraTween();
        if (instant || !IsInsideTree())
        {
            _center = target;
            _zoom   = targetZoom;
            QueueRedraw();
            return;
        }

        var fromCenter = _center;
        var fromZoom   = _zoom;
        _cameraTween = CreateTween();
        _cameraTween.TweenMethod(Callable.From<float>(t =>
        {
            _center = fromCenter.Lerp(target, t);
            _zoom   = Mathf.Lerp(fromZoom, targetZoom, t);
            QueueRedraw();
        }), 0f, 1f, 0.35f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    }

    private void StopCameraTween()
    {
        _cameraTween?.Kill();
        _cameraTween = null;
    }

    // ── Input ─────────────────────────────────────────────────────────────────

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheelUp:
                ZoomBy(ZoomSettings.Step, wheelUp.Position);
                AcceptEvent();
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheelDown:
                ZoomBy(1 / ZoomSettings.Step, wheelDown.Position);
                AcceptEvent();
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Middle } button:
                if (button.Pressed)
                {
                    _pressed = true;
                    _dragging = false;
                    _pressPosition = button.Position;
                    GrabFocus();
                }
                else if (_pressed)
                {
                    _pressed = false;
                    if (!_dragging && button.ButtonIndex == MouseButton.Left)
                        NodeClicked?.Invoke(HitTest(button.Position));
                    _dragging = false;
                }
                AcceptEvent();
                break;

            case InputEventMouseMotion motion:
                if (_pressed)
                {
                    if (!_dragging && motion.Position.DistanceTo(_pressPosition) > DragThreshold)
                    {
                        _dragging = true;
                        StopCameraTween();
                    }
                    if (_dragging)
                    {
                        _center -= motion.Relative / _zoom;
                        QueueRedraw();
                    }
                }
                else
                {
                    var hovered = HitTest(motion.Position);
                    if (hovered != _hoveredId)
                    {
                        _hoveredId = hovered;
                        QueueRedraw();
                    }
                }
                AcceptEvent();
                break;
        }
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        var id = HitTest(atPosition);
        return id is not null && DescribeNode is not null ? DescribeNode(id) : "";
    }

    /// <summary>The visible node under a screen point, or null. Recipes count only where they are drawn.</summary>
    public string? HitTest(Vector2 screen)
    {
        if (_index is null || _view is null) return null;
        var recipesShown = Detail != AtlasDetail.Far;
        return _index.HitTest(ScreenToWorld(screen), ClickTolerancePx / _zoom, id =>
            _view.CardIds.Contains(id) ||
            (_view.RecipeIds.Contains(id) && (recipesShown || _highlight?.RecipeIds.Contains(id) == true)));
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), UITheme.AtlasBackdrop);
        LastDrawnCards = 0;
        LastDrawnRecipes = 0;
        if (_graph is null || _layout is null || _index is null || _view is null) return;

        var detail  = Detail;
        var topLeft = ScreenToWorld(Vector2.Zero);
        var bottomRight = ScreenToWorld(Size);
        var visibleRect = AtlasRect.FromCorners(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
        var onScreen = _index.Query(visibleRect);

        DrawGuides();

        if (detail == AtlasDetail.Far)
            DrawFarLinks(visibleRect);
        DrawRecipeEdges(visibleRect, detail);

        var font = ThemeDB.FallbackFont;
        foreach (var id in onScreen)
        {
            if (_view.RecipeIds.Contains(id))
            {
                if (detail == AtlasDetail.Far && _highlight?.RecipeIds.Contains(id) != true) continue;
                DrawRecipe(_graph.GetRecipe(id)!, detail, font);
                LastDrawnRecipes++;
            }
        }
        foreach (var id in onScreen)
        {
            if (_view.CardIds.Contains(id))
            {
                DrawCard(_graph.GetCard(id)!, detail, font);
                LastDrawnCards++;
            }
        }

        DrawSectorLabels(font);
    }

    private float AlphaFor(string id) =>
        _highlight is null || _highlight.Contains(id) ? 1f : UITheme.AtlasDimmedAlpha;

    private void DrawGuides()
    {
        var origin = WorldToScreen(new AtlasPoint(0, 0));
        foreach (var r in _layout!.RingRadii.Values)
            DrawArc(origin, r * _zoom, 0, Mathf.Tau, 128, UITheme.AtlasGuide, 1f, true);

        var outer = _layout.RingRadii.Values.Max() + 140;
        foreach (var angle in _layout.SectorAngles.Values)
        {
            var boundary = angle + Math.PI / 6;
            DrawLine(origin, WorldToScreen(AtlasPoint.Polar(outer, boundary)), UITheme.AtlasGuide, 1f, true);
        }
    }

    /// <summary>Distance of the sector names from the centre, just outside the Base ring.</summary>
    private float SectorLabelRadius => _layout is null ? 0 : _layout.RingRadii.Values.Max() + 230;

    private void DrawSectorLabels(Font font)
    {
        var radius = SectorLabelRadius;
        var size = 30;
        foreach (var (archetype, angle) in _layout!.SectorAngles)
        {
            var text = CardTexts.ArchetypeName(archetype).ToUpperInvariant();
            var p = WorldToScreen(AtlasPoint.Polar(radius, angle));
            var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
            DrawString(font, p + new Vector2(-width / 2, size / 3f), text, HorizontalAlignment.Left, -1, size, UITheme.AtlasSectorLabel);
        }
    }

    private static bool SegmentTouches(AtlasRect rect, AtlasPoint a, AtlasPoint b) =>
        Math.Max(a.X, b.X) >= rect.X && Math.Min(a.X, b.X) <= rect.Right &&
        Math.Max(a.Y, b.Y) >= rect.Y && Math.Min(a.Y, b.Y) <= rect.Bottom;

    /// <summary>Far zoom: card → card links (DEC-ATL-004), batched by colour.</summary>
    private void DrawFarLinks(AtlasRect visible)
    {
        var toAdvanced  = new List<Vector2>();
        var toLegendary = new List<Vector2>();
        foreach (var link in _view!.Links)
        {
            var a = _layout!.PositionOf(link.IngredientId);
            var b = _layout.PositionOf(link.ResultId);
            if (!SegmentTouches(visible, a, b)) continue;
            var list = _graph!.GetCard(link.ResultId)!.Level == CardLevel.Advanced ? toAdvanced : toLegendary;
            list.Add(WorldToScreen(a));
            list.Add(WorldToScreen(b));
        }
        var dim = _highlight is null ? 1f : 0.35f;
        if (toAdvanced.Count > 0)  DrawMultiline(toAdvanced.ToArray(),  Faded(UITheme.AtlasLinkAdvanced, dim), 1f);
        if (toLegendary.Count > 0) DrawMultiline(toLegendary.ToArray(), Faded(UITheme.AtlasLinkLegendary, dim), 1f);
    }

    /// <summary>
    /// Ingredient → recipe → result edges: every visible recipe from the Mid zoom on, and at any
    /// zoom the highlighted ones (drawn on top, brighter).
    /// </summary>
    private void DrawRecipeEdges(AtlasRect visible, AtlasDetail detail)
    {
        var normal = new List<Vector2>();
        var dimmed = new List<Vector2>();
        var bright = new List<Vector2>();

        foreach (var r in _view!.Recipes)
        {
            var highlighted = _highlight?.RecipeIds.Contains(r.Id) == true;
            if (detail == AtlasDetail.Far && !highlighted) continue;

            var target = highlighted ? bright : _highlight is null ? normal : dimmed;
            var rp = _layout!.PositionOf(r.Id);
            foreach (var ingredient in r.Recipe.IngredientIds.Distinct())
            {
                var ip = _layout.PositionOf(ingredient);
                if (!SegmentTouches(visible, ip, rp)) continue;
                target.Add(WorldToScreen(ip));
                target.Add(WorldToScreen(rp));
            }
            var res = _layout.PositionOf(r.ResultId);
            if (SegmentTouches(visible, rp, res))
            {
                target.Add(WorldToScreen(rp));
                target.Add(WorldToScreen(res));
            }
        }

        if (normal.Count > 0) DrawMultiline(normal.ToArray(), UITheme.AtlasEdge, 1f);
        if (dimmed.Count > 0) DrawMultiline(dimmed.ToArray(), Faded(UITheme.AtlasEdge, 0.25f), 1f);
        if (bright.Count > 0) DrawMultiline(bright.ToArray(), UITheme.AtlasEdgeHighlight, 2f);
    }

    private void DrawRecipe(FusionRecipeNode recipe, AtlasDetail detail, Font font)
    {
        var p = WorldToScreen(_layout!.PositionOf(recipe.Id));
        var r = Mathf.Max(3f, _layout.RadiusOf(recipe.Id) * _zoom);
        var color = Faded(UITheme.AtlasRecipeColor(recipe.Kind), AlphaFor(recipe.Id));
        var diamond = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) };

        if (recipe.IsResultChoice)
        {
            // Hollow diamond: the same materials may give the other Advanced instead (DEC-ATL-002).
            DrawPolyline([.. diamond, diamond[0]], color, Mathf.Max(1.5f, r * 0.3f), true);
        }
        else
        {
            DrawColoredPolygon(diamond, color);
        }

        if (detail == AtlasDetail.Close && recipe.IsSameCard)
            DrawString(font, p + new Vector2(r + 2, r), "×2", HorizontalAlignment.Left, -1, 12, color);

        if (_highlight?.SelectedId == recipe.Id || _hoveredId == recipe.Id)
            DrawArc(p, r + 4, 0, Mathf.Tau, 24,
                _highlight?.SelectedId == recipe.Id ? UITheme.AtlasSelection : UITheme.BorderHover, 2f, true);
    }

    private void DrawCard(CardNode card, AtlasDetail detail, Font font)
    {
        var p = WorldToScreen(_layout!.PositionOf(card.Id));
        var alpha = AlphaFor(card.Id);
        var levelColor = Faded(UITheme.LevelPip(card.Level), alpha);
        var selected = _highlight?.SelectedId == card.Id;
        var hovered  = _hoveredId == card.Id;

        if (detail == AtlasDetail.Far)
        {
            var scale = card.Level switch { CardLevel.Base => 0.6f, CardLevel.Advanced => 0.65f, _ => 0.72f };
            var r = Mathf.Max(4f, _layout.RadiusOf(card.Id) * scale * _zoom);
            DrawCircle(p, r, levelColor);
            if (card.IsHybrid)
                DrawArc(p, r + 2, 0, Mathf.Tau, 16, levelColor, 1f, true);
            if (selected || hovered)
                DrawArc(p, r + 5, 0, Mathf.Tau, 24, selected ? UITheme.AtlasSelection : UITheme.BorderHover, 2f, true);
            return;
        }

        // Mid / Close: thumbnail of the existing art with a level border and element markers.
        var size = new Vector2(CardArtWidth, CardArtHeight) * _zoom;
        var rect = new Rect2(p - size / 2, size);
        DrawRect(rect, Faded(UITheme.BgCard, alpha));
        if (CardArt.ForCard(card.Definition) is { } art)
            DrawTextureRect(art, rect, false, new Color(1, 1, 1, alpha));

        var border = selected ? UITheme.AtlasSelection : hovered ? UITheme.BorderHover : levelColor;
        var borderWidth = card.IsHybrid ? 3f : 2f;
        DrawRect(rect, Faded(border, selected || hovered ? 1f : alpha), false, selected ? 3f : borderWidth);
        if (card.IsHybrid)
            DrawRect(rect.Grow(3f), levelColor, false, 1f);

        var dot = Mathf.Max(2.5f, 5f * _zoom);
        for (var i = 0; i < card.Elements.Count; i++)
        {
            var c = new Vector2(rect.Position.X + dot * 1.6f + i * dot * 2.4f, rect.End.Y - dot * 1.6f);
            DrawCircle(c, dot + 1, Faded(UITheme.BgDeep, alpha));
            DrawCircle(c, dot, Faded(UITheme.ElementColor(card.Elements[i]), alpha));
        }

        if (detail != AtlasDetail.Close) return;

        // Power badge in the top-right corner, name and attributes under the card.
        var power = card.Power.ToString();
        var badge = new Vector2(rect.End.X - 9, rect.Position.Y + 9);
        DrawCircle(badge, 10, Faded(UITheme.BgDeep, alpha));
        DrawString(font, badge + new Vector2(-4 * power.Length, 5), power, HorizontalAlignment.Left, -1, 13, Faded(UITheme.TextPower, alpha));

        var name = card.Name;
        var attributes = $"{string.Join("/", card.Archetypes.Select(CardTexts.ArchetypeName))} · {string.Join("/", card.Elements.Select(CardTexts.ElementName))}";
        DrawCentered(font, name, new Vector2(p.X, rect.End.Y + 15), 13, Faded(UITheme.TextPrimary, alpha));
        DrawCentered(font, attributes, new Vector2(p.X, rect.End.Y + 30), 11, Faded(UITheme.TextSecondary, alpha));
    }

    private void DrawCentered(Font font, string text, Vector2 baseline, int size, Color color)
    {
        var width = font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        // Dark plate behind the text, so it stays legible over edges and recipe markers.
        var plate = new Rect2(baseline.X - width / 2 - 3, baseline.Y - size + 1, width + 6, size + 3);
        DrawRect(plate, Faded(UITheme.BgDeep, 0.85f * color.A));
        DrawString(font, baseline - new Vector2(width / 2, 0), text, HorizontalAlignment.Left, -1, size, color);
    }

    private static Color Faded(Color c, float alpha) => new(c.R, c.G, c.B, c.A * alpha);
}
