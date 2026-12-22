using System.Linq;
using Demos.Application;
using Demos.Domain.Economy;
using Godot;

namespace Demos.Game;

/// <summary>
/// Économie → Transport, section « Accords entre communes » (décidé le 8 décembre 2026) : les accords de la commune du
/// menu (qu'elle envoie ou qu'elle reçoive), un bouton « Rompre » pour chacun, puis le formulaire d'un nouvel accord au
/// départ de cette commune, avec son coût en légitimité.
/// </summary>
public partial class TransportPage
{
    private VBoxContainer _accords = null!;
    private OptionButton _accordTo = null!;
    private OptionButton _accordProduct = null!;
    private SpinBox _accordQuantity = null!;
    private OptionButton _accordPrice = null!;
    private Label _accordCost = null!;
    private Label _accordAnswer = null!;
    private string _accordsShown = "", _accordChoicesShown = "";

    private void BuildAccords()
    {
        var title = new Label { Text = "Accords entre communes", TooltipText = AccordText.Hint, MouseFilter = MouseFilterEnum.Pass };
        title.AddThemeColorOverride("font_color", UiTheme.Accent);
        AddChild(title);

        _accords = new VBoxContainer();
        _accords.AddThemeConstantOverride("separation", 2);
        AddChild(_accords);

        // Le formulaire passe à la ligne plutôt que d'élargir la page au-delà du panneau.
        var form = new HFlowContainer();
        form.AddThemeConstantOverride("h_separation", 6);
        form.AddThemeConstantOverride("v_separation", 4);
        form.AddChild(new Label { Text = "Envoyer", TooltipText = AccordText.Hint, MouseFilter = MouseFilterEnum.Pass });
        _accordQuantity = new SpinBox { MinValue = 0, MaxValue = 100_000, Step = 10, Suffix = "/jour", AllowGreater = true, CustomMinimumSize = new Vector2(110, 0) };
        _accordQuantity.ValueChanged += _ => RefreshAccordCost();
        form.AddChild(_accordQuantity);
        _accordProduct = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(180, 0) };
        _accordProduct.ItemSelected += _ => RefreshAccordCost();
        form.AddChild(_accordProduct);
        form.AddChild(new Label { Text = "à" });
        _accordTo = new OptionButton { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(160, 0) };
        form.AddChild(_accordTo);
        _accordPrice = new OptionButton { FocusMode = FocusModeEnum.None };
        // Une liste déroulante n'interprète pas le BBCode : texte simple, et l'insigne du pôle en icône.
        foreach (var price in AccordText.Prices)
        {
            var pole = CommuneAccords.PoleOf(price);
            var label = $"{pole.Code} {AccordText.PriceName(price)}";
            if (IconRegistry.GetPoleIcon(pole, 16) is { } icon)
                _accordPrice.AddIconItem(icon, label);
            else
                _accordPrice.AddItem($"● {label}");
        }
        _accordPrice.Selected = 0;
        _accordPrice.ItemSelected += _ => RefreshAccordCost();
        form.AddChild(_accordPrice);
        var sign = new Button { Text = "Signer", FocusMode = FocusModeEnum.None };
        sign.Pressed += SignAccord;
        form.AddChild(sign);
        AddChild(form);

        _accordCost = UiTheme.Caption("");
        AddChild(_accordCost);
        _accordAnswer = UiTheme.Caption("");
        _accordAnswer.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(_accordAnswer);
    }

    private AccordPrice SelectedPrice => AccordText.Prices[System.Math.Clamp(_accordPrice.Selected, 0, AccordText.Prices.Count - 1)];

    private static string? Selected(OptionButton options) =>
        options.Selected >= 0 && options.Selected < options.ItemCount ? options.GetItemMetadata(options.Selected).AsString() : null;

    private void SignAccord()
    {
        if (_focus.Id is not { } from || Selected(_accordTo) is not { } to || Selected(_accordProduct) is not { } productId)
            return;
        _accordAnswer.Text = _desk.SignAccord(from, to, productId, _accordQuantity.Value, SelectedPrice);
        _accordsShown = "";
    }

    private void RefreshAccordCost()
    {
        if (_focus.Id is not { } from || Selected(_accordProduct) is not { } productId || _accordQuantity.Value <= 0)
        {
            _accordCost.Text = "";
            return;
        }
        var (pole, cost) = _view.AccordCostOf(from, productId, _accordQuantity.Value, SelectedPrice);
        _accordCost.Text = $"Signature : {cost:0.#} {pole.Code}.";
    }

    private void RefreshAccords(string communeId)
    {
        // Les choix du formulaire : les autres communes et les produits qui se stockent.
        var others = _view.CommuneNames().Where(c => c.Id != communeId).ToList();
        var products = _view.AccordProducts();
        var choices = $"{communeId}|{string.Join(";", others.Select(c => c.Id + c.Name))}|{products.Count}";
        if (choices != _accordChoicesShown)
        {
            _accordChoicesShown = choices;
            Fill(_accordTo, others);
            Fill(_accordProduct, products);
            RefreshAccordCost();
        }

        var accords = _view.AccordsOf(communeId);
        var shown = string.Join(";", accords.Select(a => $"{a.Id}:{a.SentLastDay:0.#}:{a.CanTrade}"));
        if (shown == _accordsShown)
            return;
        _accordsShown = shown;
        foreach (var child in _accords.GetChildren())
            child.QueueFree();
        if (accords.Count == 0)
        {
            _accords.AddChild(UiTheme.Caption("Aucun accord pour cette commune."));
            return;
        }
        foreach (var accord in accords)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var direction = accord.FromCommuneId == communeId ? $"vers {accord.ToName}" : $"de {accord.FromName}";
            var price = accord.Price == AccordPrice.Gift ? "en don" : $"{AccordText.PriceName(accord.Price)} ({accord.UnitPrice:0.##} l'unité)";
            var state = accord.CanTrade
                ? $"parti hier : {accord.SentLastDay:N0}"
                : "ne livre pas : aucun bâtiment logistique";
            row.AddChild(new Label
            {
                Text = $"{accord.QuantityPerDay:N0} {accord.ProductName} par jour {direction}, {price} — {state}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });
            var id = accord.Id;
            var breakButton = new Button { Text = "Rompre", FocusMode = FocusModeEnum.None, TooltipText = "Rompre l'accord : gratuit." };
            breakButton.Pressed += () =>
            {
                _accordAnswer.Text = _desk.BreakAccord(id);
                _accordsShown = "";
            };
            row.AddChild(breakButton);
            _accords.AddChild(row);
        }
    }

    private static void Fill(OptionButton options, System.Collections.Generic.IReadOnlyList<(string Id, string Name)> items)
    {
        var selected = Selected(options);
        options.Clear();
        foreach (var (id, name) in items)
        {
            options.AddItem(name);
            options.SetItemMetadata(options.ItemCount - 1, id);
            if (id == selected)
                options.Selected = options.ItemCount - 1;
        }
        if (options.Selected < 0 && options.ItemCount > 0)
            options.Selected = 0;
    }
}
