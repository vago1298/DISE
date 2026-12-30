using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;

namespace CadLink.App;

/// <summary>
/// Los libros aparte que hacen los botones de CadLink: «DISEÑAR TODAS LAS TRABES» deja cada trabe del modelo en su propio
/// libro (una copia del de trabes con la hoja TRABE de esa trabe), «DISEÑAR TRABE» la que se escoge y «AGREGAR TRABE» uno nuevo
/// con la hoja de la empresa (CadLink.Memorias/Macros/CadLinkTrabes.bas y CopiasVba.cs).
/// </summary>
/// <remarks>
/// La macro escribe cada copia (CadLink.Copias) donde van hoy las de «Copia nueva»: en la carpeta de las hojas de la memoria
/// abierta, y entonces se agrega a la memoria con su seccion, como «Agregar hoja» (la memoria junta las copias del mismo libro en
/// una sola seccion); sin memoria, en Documentos\CadLink\Hojas de cálculo. Aqui solo se dice donde, se registra cada una y, al
/// terminar, se abre la de una sola trabe para revisarla o llenarla. Todo lo demas (los nombres, no pisar una copia que ya esta,
/// escribir el libro) es de CadLink.Memorias, que se prueba en tools/prueba-macros-etabs (DisenoDeTrabes.cs).
/// </remarks>
public partial class MainWindow
{
    /// <summary>Donde van las copias de los botones de CadLink: las hojas de la memoria abierta, o las copias sueltas.</summary>
    private string CarpetaDeCopias() =>
        _memoria is not null && _rutaMemoria is not null ? Path.Combine(CarpetaMemoria, ArchivoMemoria.CarpetaHojas) : CarpetaHojasSueltas;

    /// <summary>La hoja de la empresa de esa entrada del catalogo (Plantillas/Hojas), o null si no esta.</summary>
    private string? PlantillaDe(HojaCatalogo entrada)
    {
        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", entrada.Archivo);
        return File.Exists(plantilla) ? plantilla : null;
    }

    /// <summary>
    /// Una copia que acaba de escribir un boton de CadLink (en el hilo de la ventana): lo que CadLink tuviera de ese archivo se
    /// olvida (se reemplazo) y, si es nueva y hay memoria abierta, entra a la memoria con su seccion. «leidas»: sus secciones, ya
    /// leidas en el hilo de la macro (MainWindow.Fluidez.cs), para no leer el libro aqui.
    /// </summary>
    private void CopiaDeUnBoton(string ruta, bool nueva, HojaCatalogo? entrada, (List<SeccionDelLibro> Secciones, bool ConTabla)? leidas = null)
    {
        _motores.Remove(ruta);
        _macrosDeLibros.Remove(ruta);

        if (nueva && entrada is not null && _memoria is not null && _rutaMemoria is not null && DentroDeLaMemoria(ruta))
        {
            AgregarLibro(ruta, entrada, entrada.Capitulo, entrada.Titulo, leidas);
        }
    }

    /// <summary>
    /// Al terminar un boton de CadLink que hizo copias: el panel las pone en verde (las de la memoria) y, si fue una sola trabe
    /// («DISEÑAR TRABE» o «AGREGAR TRABE»), se abre aqui, como «Editar en CadLink» de la memoria.
    /// </summary>
    private void AbrirCopiaDeUnBoton(IReadOnlyList<(string Ruta, bool Nueva)> copias, string macro)
    {
        if (copias.Count == 0)
        {
            return;
        }

        RefrescarListaHojas();
        var una = macro.EndsWith(MacrosDeCadLink.DisenarUna, StringComparison.OrdinalIgnoreCase)
                  || macro.EndsWith(MacrosDeCadLink.AgregarUna, StringComparison.OrdinalIgnoreCase);

        if (!una || copias.Count != 1 || !File.Exists(copias[0].Ruta))
        {
            HojaEstadoText.Text += $" · {copias.Count} " + (copias.Count == 1 ? "libro aparte" : "libros aparte") +
                                   (_memoria is null ? $" en {CarpetaHojasSueltas}." : " en la memoria (Memorias › la sección › «Editar en CadLink»).");
            return;
        }

        var ruta = copias[0].Ruta;
        _hojaFija = ruta;
        _hojaRuta = ruta;
        LlenarPestanasDeHoja();
        HojaEstadoText.Text = $"Abierto el libro de la trabe: {Path.GetFileName(ruta)}" +
                              (_memoria is null ? $" (en {CarpetaHojasSueltas})." : " (ya está en la memoria, en su sección).");
    }
}
