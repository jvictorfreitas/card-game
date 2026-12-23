using Godot;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Services;

namespace CardGame.Godot.Components;

/// <summary>
/// Full-screen overlay shown before confirming a fusion (DEC-UI-006).
/// Displays mat1 + mat2 → result. Confirm is disabled when the fusion is invalid.
/// Does NOT mutate game state — GameScene calls GameManager.PreviewFusion(cmd) first.
/// </summary>
public partial class FusionPreview : Control
{
    private PackedScene _cardViewScene = null!;

    private Control _mat1CardArea   = null!;
    private Control _mat2CardArea   = null!;
    private Control _resultCardArea = null!;
    private Label   _resultCaption  = null!;

    // Result details (issue #39): same content as the side details panel, without art/status.
    private VBoxContainer   _detailsColumn      = null!;
    private CardDetailsView _detailsView        = null!;
    private Label           _detailsPlaceholder = null!;
    private CardInstance?   _detailsDefault;   // chosen/only result; shown when no option is hovered
    private string? _hint;
    private Label   _errorLabel     = null!;
    private Label   _hintLabel      = null!;
    private Button  _confirmBtn     = null!;
    private Button  _cancelBtn      = null!;

    private FuseCommand? _pendingCmd;

    /// <summary>Raised when the player confirms the fusion. GameScene sends the command.</summary>
    public event Action<FuseCommand>? FusionConfirmed;

    public override void _Ready()
    {
        _cardViewScene = GD.Load<PackedScene>("res://scenes/components/CardView.tscn");

        MouseFilter = MouseFilterEnum.Stop;

        // Dim background
        var bg = new Panel();
        var bgStyle = new StyleBoxFlat();
        bgStyle.BgColor = new Color(0, 0, 0, 0.78f);
        bg.AddThemeStyleboxOverride("panel", bgStyle);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bg.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(bg);

        // Centered content panel
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.MouseFilter = MouseFilterEnum.Pass;
        AddChild(center);

        // PanelContainer: grows with its content (two result options + details column, issue #39)
        var panelBox = new PanelContainer();
        var panelStyle = new StyleBoxFlat();
        panelStyle.BgColor = UITheme.BgPanel;
        panelStyle.SetBorderWidthAll(2);
        panelStyle.BorderColor = UITheme.BorderMaterial;
        panelStyle.SetCornerRadiusAll(8);
        panelBox.AddThemeStyleboxOverride("panel", panelStyle);
        panelBox.CustomMinimumSize = new Vector2(680, 380);
        center.AddChild(panelBox);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left",   UITheme.PanelPadding + 4);
        margin.AddThemeConstantOverride("margin_right",  UITheme.PanelPadding + 4);
        margin.AddThemeConstantOverride("margin_top",    UITheme.PanelPadding);
        margin.AddThemeConstantOverride("margin_bottom", UITheme.PanelPadding);
        panelBox.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 16);
        margin.AddChild(vbox);

        var title = new Label { Text = "Prévia de Fusão" };
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddThemeFontSizeOverride("font_size", UITheme.FontSizeTitle);
        title.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        vbox.AddChild(title);

        // Materials row
        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 16);
        hbox.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        vbox.AddChild(hbox);

        (_mat1CardArea,   var mat1Slot)   = AddCardSlot(hbox, "Material 1");
        AddSeparatorLabel(hbox, "+");
        (_mat2CardArea,   var _)          = AddCardSlot(hbox, "Material 2");
        AddSeparatorLabel(hbox, "→");
        (_resultCardArea, var resultSlot) = AddCardSlot(hbox, "Resultado");
        BuildDetailsColumn(hbox);

        _ = mat1Slot; // suppress unused warning
        _resultCaption = resultSlot.GetChild<Label>(0);

        // Error / incompatible message
        _errorLabel = new Label();
        _errorLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _errorLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeHud);
        _errorLabel.AddThemeColorOverride("font_color", UITheme.TextHpLow);
        _errorLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _errorLabel.Visible = false;
        vbox.AddChild(_errorLabel);

        // Next-step hint (e.g. hand+hand: destination chosen after confirming — DEC-UI-009)
        _hintLabel = new Label();
        _hintLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _hintLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        _hintLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _hintLabel.Visible = false;
        vbox.AddChild(_hintLabel);

        // Buttons
        var btnBox = new HBoxContainer();
        btnBox.AddThemeConstantOverride("separation", 16);
        btnBox.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        vbox.AddChild(btnBox);

        _confirmBtn = new Button { Text = "Confirmar Fusão" };
        _confirmBtn.CustomMinimumSize = new Vector2(190, 44);
        _confirmBtn.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _confirmBtn.Pressed += OnConfirmPressed;
        btnBox.AddChild(_confirmBtn);

        _cancelBtn = new Button { Text = "Cancelar" };
        _cancelBtn.CustomMinimumSize = new Vector2(130, 44);
        _cancelBtn.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _cancelBtn.Pressed += OnCancelPressed;
        btnBox.AddChild(_cancelBtn);

        Visible = false;
    }

    /// <summary>Populates the overlay with the fusion preview and shows it.</summary>
    public void Present(FuseCommand cmd, FusionValidation validation, string? hint = null)
    {
        _pendingCmd = cmd;
        _hint       = hint;
        _hintLabel.Text    = hint ?? "";
        _hintLabel.Visible = hint != null && validation.IsValid;

        // Resolve instances from GameState when validation did not resolve them (e.g. early failure)
        var state = GameManager.Instance.State;
        var mat1 = validation.Material1 ?? ResolveInstance(state, cmd.Player, cmd.Material1);
        var mat2 = validation.Material2 ?? ResolveInstance(state, cmd.Player, cmd.Material2);

        UI.PlaytestLog.FusionPreviewShown(cmd, validation, mat1, mat2);

        PopulateCardArea(_mat1CardArea, mat1);
        PopulateCardArea(_mat2CardArea, mat2);

        _resultCaption.Text = validation.RequiresResultChoice ? "Resultado — escolha um" : "Resultado";
        _resultCardArea.CustomMinimumSize = new Vector2(
            validation.RequiresResultChoice ? UITheme.CardWidthBoard * 2 + ResultOptionGap : UITheme.CardWidthBoard,
            UITheme.CardHeightBoard);

        // Details of the result (issue #39): the only result, or the chosen option of a mixed
        // Base+Base fusion; hovering an option shows it temporarily. Hidden for invalid fusions.
        _detailsDefault = validation.IsValid && validation.ResultDefinition != null
            ? CardInstance.Create(validation.ResultDefinition, cmd.Player)
            : null;
        _detailsColumn.Visible = validation.IsValid || validation.RequiresResultChoice;
        ShowDetails(_detailsDefault);

        if (validation.RequiresResultChoice)
        {
            // DEC-FUS-006: Base+Base of different archetypes — the player picks the Advanced card.
            PopulateResultOptions(cmd, validation);
            var choiceMissing = cmd.ResultArchetype is null;
            _errorLabel.Text     = choiceMissing ? "" : UI.FusionMessages.ToPortuguese(validation.Error);
            _errorLabel.Visible  = !validation.IsValid && !choiceMissing;
            _confirmBtn.Disabled = !validation.IsValid;
            if (choiceMissing)
            {
                _hintLabel.Text    = "Clique na Avançada que deseja criar.";
                _hintLabel.Visible = true;
            }
        }
        else if (validation.IsValid && validation.ResultDefinition != null)
        {
            var tempResult = CardInstance.Create(validation.ResultDefinition, cmd.Player);
            PopulateCardArea(_resultCardArea, tempResult);
            _errorLabel.Visible  = false;
            _confirmBtn.Disabled = false;
        }
        else
        {
            PopulateInvalidResult(_resultCardArea);
            _errorLabel.Text     = UI.FusionMessages.ToPortuguese(validation.Error);
            _errorLabel.Visible  = true;
            _confirmBtn.Disabled = true;
        }

        Show();
    }

    private static CardInstance? ResolveInstance(GameState state, PlayerId player, FusionMaterial material)
    {
        if (material.BoardPosition.HasValue)
            return state.Board.GetAt(material.BoardPosition.Value);
        return state.GetPlayer(player).Hand.FirstOrDefault(c => c.InstanceId == material.InstanceId);
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private void PopulateInvalidResult(Control area)
    {
        var children = area.GetChildren().ToArray();
        foreach (var child in children)
        {
            area.RemoveChild(child);
            child.QueueFree();
        }

        var style = new StyleBoxFlat();
        style.BgColor = new Color(0.25f, 0.04f, 0.04f, 0.95f);
        style.SetBorderWidthAll(2);
        style.BorderColor = UITheme.TextHpLow;
        style.SetCornerRadiusAll(4);
        var panel = new Panel();
        panel.AddThemeStyleboxOverride("panel", style);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        area.AddChild(panel);

        var label = new Label { Text = "✕" };
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment   = VerticalAlignment.Center;
        label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        label.AddThemeFontSizeOverride("font_size", UITheme.FontSizeTitle);
        label.AddThemeColorOverride("font_color", UITheme.TextHpLow);
        area.AddChild(label);
    }

    private const int ResultOptionGap = 12;

    /// <summary>
    /// Shows every possible result side by side as a button (DEC-FUS-006). Preview CardViews
    /// ignore the mouse (F2), so each card sits inside a flat Button that takes the click.
    /// Choosing re-runs the Core preview with the chosen archetype — no rule is evaluated here.
    /// </summary>
    private void PopulateResultOptions(FuseCommand cmd, FusionValidation validation)
    {
        foreach (var child in _resultCardArea.GetChildren().ToArray())
        {
            _resultCardArea.RemoveChild(child);
            child.QueueFree();
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ResultOptionGap);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _resultCardArea.AddChild(row);

        foreach (var option in validation.ResultOptions)
        {
            var archetype = option.Archetypes[0];
            var button = new Button
            {
                Flat              = true,
                CustomMinimumSize = new Vector2(UITheme.CardWidthBoard, UITheme.CardHeightBoard),
                TooltipText       = $"Criar {option.Name}",
            };
            button.Pressed += () => ChooseResult(cmd with { ResultArchetype = archetype });
            var optionCard = CardInstance.Create(option, cmd.Player);
            button.MouseEntered += () => ShowDetails(optionCard);
            button.MouseExited  += () => ShowDetails(_detailsDefault);
            row.AddChild(button);

            var view = _cardViewScene.Instantiate<CardView>();
            view.IsHandCard = false;
            view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            button.AddChild(view);
            view.Bind(CardInstance.Create(option, cmd.Player));

            var chosen = cmd.ResultArchetype == archetype;
            view.SetVisualState(chosen ? CardVisualState.Selected : CardVisualState.Normal);
            if (cmd.ResultArchetype != null && !chosen)
                view.Modulate = new Color(1, 1, 1, 0.45f);
        }
    }

    private void BuildDetailsColumn(HBoxContainer parent)
    {
        parent.AddChild(new VSeparator());

        _detailsColumn = new VBoxContainer { Name = "ResultDetails", CustomMinimumSize = new Vector2(280, 0) };
        _detailsColumn.AddThemeConstantOverride("separation", 6);
        parent.AddChild(_detailsColumn);

        var caption = new Label { Text = "Detalhes do resultado" };
        caption.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        caption.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _detailsColumn.AddChild(caption);

        _detailsPlaceholder = new Label
        {
            Text         = "Passe o mouse sobre uma opção para ver os detalhes.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _detailsPlaceholder.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        _detailsPlaceholder.AddThemeColorOverride("font_color", UITheme.TextMuted);
        _detailsColumn.AddChild(_detailsPlaceholder);

        _detailsView = new CardDetailsView(showArt: false, showStatus: false);
        _detailsColumn.AddChild(_detailsView);
    }

    /// <summary>Shows a result card in the details column, or the placeholder when null.</summary>
    private void ShowDetails(CardInstance? card)
    {
        _detailsPlaceholder.Visible = card is null;
        _detailsView.Visible        = card is not null;
        if (card is not null)
            _detailsView.Present(card);
    }

    private void ChooseResult(FuseCommand chosen)
    {
        UI.PlaytestLog.FusionResultChosen(chosen);
        Present(chosen, GameManager.Instance.PreviewFusion(chosen), _hint);
    }

    private void PopulateCardArea(Control area, CardInstance? card)
    {
        // Synchronously remove all old children
        var children = area.GetChildren().ToArray();
        foreach (var child in children)
        {
            area.RemoveChild(child);
            child.QueueFree();
        }

        if (card is null) return;

        var view = _cardViewScene.Instantiate<CardView>();
        view.IsHandCard = false;
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        area.AddChild(view);
        view.Bind(card);
    }

    private static (Control cardArea, VBoxContainer slot) AddCardSlot(HBoxContainer parent, string caption)
    {
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        parent.AddChild(vbox);

        var label = new Label { Text = caption };
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        label.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        vbox.AddChild(label);

        var area = new Control();
        area.CustomMinimumSize = new Vector2(UITheme.CardWidthBoard, UITheme.CardHeightBoard);
        vbox.AddChild(area);

        return (area, vbox);
    }

    private static void AddSeparatorLabel(HBoxContainer parent, string text)
    {
        var lbl = new Label { Text = text };
        lbl.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        lbl.AddThemeFontSizeOverride("font_size", UITheme.FontSizeTitle);
        lbl.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        parent.AddChild(lbl);
    }

    private void OnConfirmPressed()
    {
        if (_pendingCmd is null) return;
        var cmd = _pendingCmd;
        _pendingCmd = null;
        Hide();
        UI.PlaytestLog.FusionPreviewClosed(confirmed: true);
        FusionConfirmed?.Invoke(cmd);
    }

    private void OnCancelPressed()
    {
        _pendingCmd = null;
        Hide();
        UI.PlaytestLog.FusionPreviewClosed(confirmed: false);
    }
}
