using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Ludus.Domain;

namespace Ludus.App.Views;

/// <summary>A text of the program, which changes by itself with the language: {views:Text common.save}.</summary>
[MarkupExtensionReturnType(typeof(object))]
public class TextExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => To(Key).ProvideValue(serviceProvider);

    public static Binding To(string key) => new($"[{key}]") { Source = Source.Instance, Mode = BindingMode.OneWay };

    private sealed class Source : INotifyPropertyChanged
    {
        public static readonly Source Instance = new();

        private Source() => Texts.Current.Changed += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));

        public event PropertyChangedEventHandler? PropertyChanged;

        public string this[string key] => Texts.Get(key);
    }
}
