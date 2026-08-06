using CommunityToolkit.Mvvm.ComponentModel;

namespace EscanerVC_App.ViewModels;

/// <summary>Fila del selector de items faltantes (checklist). Port de crear_checkbox_item.</summary>
public partial class SelectableMissingItem : ObservableObject
{
    public string Item { get; }
    public string Nom { get; }
    public string Descripcion { get; }

    public string InfoTexto
    {
        get
        {
            var partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(Descripcion))
            {
                partes.Add($"Desc: {Descripcion}");
            }
            if (!string.IsNullOrWhiteSpace(Nom))
            {
                partes.Add($"NOM: {Nom}");
            }
            return string.Join(" | ", partes);
        }
    }

    [ObservableProperty]
    private bool _isSelected;

    public SelectableMissingItem(string item, string nom, string descripcion)
    {
        Item = item;
        Nom = nom;
        Descripcion = descripcion;
    }
}
