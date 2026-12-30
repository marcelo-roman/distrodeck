using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.App.Views;

public partial class FormView : UserControl
{
    private const double GalleryFrom = 780, InputHeight = 40, InputFontSize = 15, LabelFontSize = 14;

    private readonly List<Control> _inputs = [];
    private FormViewModel? _form;
    private CheckBox? _toggle;
    private FrameworkElement? _galleryCell;

    public FormView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => ShowForm(e.NewValue as FormViewModel);
        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged) ShowGallery();
        };
    }

    private bool IsQuestion => _inputs.Count == 0 && _toggle is null;

    private void ShowForm(FormViewModel? form)
    {
        (_form, _toggle, _galleryCell) = (form, null, null);
        _inputs.Clear();
        Fields.Children.Clear();
        BindingOperations.ClearAllBindings(Gallery);
        Gallery.ItemsSource = null;
        if (form is null) return;

        foreach (var field in form.Request.Fields) AddField(field);
        if (form.Request.Toggle is var (label, isOn)) AddCell(CreateSwitchCell(label, _toggle = CreateSwitch(isOn)), label, _toggle);
        (Question.Visibility, Form.Visibility) = IsQuestion ? (Visibility.Visible, Visibility.Collapsed) : (Visibility.Collapsed, Visibility.Visible);
        ShowGallery();
        Dispatcher.BeginInvoke(FocusFirstInput, DispatcherPriority.Input);
    }

    private void AddField(FormField field)
    {
        var input = CreateInput(field);
        _inputs.Add(input);
        FrameworkElement cell = input is CheckBox box ? CreateSwitchCell(field.Label, box) : CreateCell(field.Label, input, field.Browse);
        AddCell(cell, field.Label, input);
        if (field.Logos is not null) UseGallery(cell, (ComboBox)input, field.Label);
    }

    private void AddCell(FrameworkElement cell, string label, Control input)
    {
        AutomationProperties.SetName(input, label);
        Fields.Children.Add(cell);
    }

    private static StackPanel CreateCell(string label, Control input, Func<string?>? browse)
    {
        (input.MinHeight, input.FontSize, input.VerticalContentAlignment) = (InputHeight, InputFontSize, input is TextBox { AcceptsReturn: true } ? VerticalAlignment.Top : VerticalAlignment.Center);
        var text = new TextBlock { Text = label, FontSize = LabelFontSize, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        return new()
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { new Label { Content = text, Target = input, Padding = new(0), Margin = new(0, 0, 0, 8) }, browse is null ? input : AddBrowse((TextBox)input, browse) },
        };
    }

    private static DockPanel AddBrowse(TextBox input, Func<string?> browse)
    {
        var button = new Button { Content = Strings.Browse, MinHeight = InputHeight, FontSize = InputFontSize, Margin = new(8, 0, 0, 0) };
        button.Click += (_, _) => input.Text = browse() ?? input.Text;
        DockPanel.SetDock(button, Dock.Right);
        return new() { Children = { button, input } };
    }

    private static Border CreateSwitchCell(string label, CheckBox box)
    {
        DockPanel.SetDock(box, Dock.Right);
        var text = new TextBlock { Text = label, FontSize = LabelFontSize, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 16, 0) };
        var cell = new Border { Child = new DockPanel { Children = { box, text } }, Padding = new(14, 8, 14, 8), MinHeight = InputHeight, VerticalAlignment = VerticalAlignment.Bottom };
        cell.SetResourceReference(StyleProperty, "Card");
        return cell;
    }

    private static CheckBox CreateSwitch(bool isOn)
    {
        var box = new CheckBox { IsChecked = isOn, VerticalAlignment = VerticalAlignment.Center };
        box.SetResourceReference(StyleProperty, "ToggleSwitch");
        return box;
    }

    private static Control CreateInput(FormField field)
    {
        if (field.IsSwitch) return CreateSwitch(FormField.ReadSwitch(field.Value));
        if (field.IsSecret) return new PasswordBox { Password = field.Value };
        if (field.IsMultiline) return CreateLines(field.Value);
        if (field.Choices is null) return new TextBox { Text = field.Value, IsReadOnly = field.Browse is not null };
        List<FormChoice> choices = [.. field.Choices.Select((text, index) => new FormChoice(text, field.Logos?[index]))];
        var list = new ComboBox { ItemsSource = choices, SelectedItem = choices.Find(c => c.Text == field.Value), HorizontalAlignment = HorizontalAlignment.Stretch };
        list.SetResourceReference(ItemsControl.ItemTemplateProperty, "ChoiceTemplate");
        return list;
    }

    // Enter writes a new line. Tab leaves the field.
    private static TextBox CreateLines(string text) => new()
    {
        Text = text,
        AcceptsReturn = true,
        MinLines = 3,
        MaxLines = 8,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    private void UseGallery(FrameworkElement cell, ComboBox list, string label)
    {
        _galleryCell = cell;
        AutomationProperties.SetName(Gallery, label);
        Gallery.ItemsSource = list.ItemsSource;
        Gallery.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, new Binding(nameof(list.SelectedItem)) { Source = list, Mode = BindingMode.TwoWay });
    }

    private void ShowGallery()
    {
        var isShown = _galleryCell is not null && ActualWidth >= GalleryFrom;
        Gallery.Visibility = Chosen.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;
        if (_galleryCell is not null) _galleryCell.Visibility = isShown ? Visibility.Collapsed : Visibility.Visible;
        GalleryColumn.Width = isShown ? new(2, GridUnitType.Star) : new(0);
        (FieldsColumn.MinWidth, FieldsColumn.MaxWidth) = isShown ? (340, 560) : (0, double.PositiveInfinity);
    }

    private static string ReadInput(Control input) => input switch
    {
        CheckBox box => FormField.WriteSwitch(box.IsChecked == true),
        ComboBox list => list.SelectedItem?.ToString() ?? "",
        PasswordBox secret => secret.Password.Trim(),
        _ => ((TextBox)input).Text.Trim(),
    };

    private void FocusFirstInput()
    {
        if (IsQuestion) Confirm.Focus();
        else if (Gallery.IsVisible) (Gallery.ItemContainerGenerator.ContainerFromItem(Gallery.SelectedItem) as UIElement)?.Focus();
        else (_inputs.FirstOrDefault() ?? _toggle)?.Focus();
        (_inputs.FirstOrDefault() as TextBox)?.SelectAll();
    }

    private void OnAccept(object sender, RoutedEventArgs e) => _form?.Accept(new([.. _inputs.Select(ReadInput)], _toggle?.IsChecked == true));
}
