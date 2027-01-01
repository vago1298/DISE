using System.Text;
using System.Windows;
using System.Windows.Controls;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace CadLink.App;

/// <summary>
/// La pestaña «Hojas de cálculo»: las hojas de la empresa para calcular desde CadLink.
/// </summary>
/// <remarks>
/// <para>
/// El calculo lo hace EXCEL, con las formulas y las macros de cada libro tal como estan (es lo
/// que se acordo: los calculos no se reescriben, y asi no se pierde nada de lo ya revisado).
/// CadLink guarda la copia de trabajo, la abre en Excel y muestra aqui la hoja con los valores
/// que Excel tiene en ese momento (ExcelEnVivo, cada 1.5 s), sin necesidad de guardar.
/// </para>
/// <para>
/// La copia de trabajo es la de la memoria abierta (carpeta «hojas» de la memoria, y la hoja
/// entra sola en su capitulo). Sin memoria abierta, va a Documentos\CadLink\Hojas de cálculo.
/// MDOC Viento esta en la lista para tenerlo todo en un solo lugar: lleva a su pestaña.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private readonly ArmadorMemoria _armadorHojas = new(string.Empty);
    private HojaCatalogo? _hojaEntrada;
    private string? _hojaRuta;
    private WebView2? _vistaHoja;
    private bool _hojaSinWebView;
    private string _hojaFirma = string.Empty;
    private bool _pintandoHoja;
    private bool _cargandoHojas;
    private string _hojaScroll = "0,0";

    private static string CarpetaHojasSueltas =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CadLink", "Hojas de cálculo");

    private System.Windows.Threading.DispatcherTimer? _timerGuardarHoja;
    private readonly HashSet<string> _hojasPorGuardar = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Una celda editada en la vista de la hoja: se escribe con Excel (que recalcula), se vuelve
    /// a pintar la hoja con los resultados y, tras una pausa, se guarda el libro para que la
    /// memoria lo tome.
    /// </summary>
    private void OnHojaCeldaEditada(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        var fila = 0;
        var columna = 0;
        var valor = string.Empty;

        try
        {
            using var j = System.Text.Json.JsonDocument.Parse(e.WebMessageAsJson);

            // La app pide otra hoja del libro.
            if (j.RootElement.TryGetProperty("hoja", out var otraHoja))
            {
                var nombre = otraHoja.GetString();
                HojaPestanaCombo.SelectedItem = HojaPestanaCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as string == nombre)
                                                ?? HojaPestanaCombo.SelectedItem;
                return;
            }

            // Un boton de macro de la hoja.
            if (j.RootElement.TryGetProperty("macro", out var macro))
            {
                EjecutarBoton(macro.GetString() ?? string.Empty,
                    j.RootElement.TryGetProperty("texto", out var tx) ? tx.GetString() ?? string.Empty : string.Empty);
                return;
            }

            fila = j.RootElement.GetProperty("f").GetInt32();
            columna = j.RootElement.GetProperty("c").GetInt32();
            valor = j.RootElement.GetProperty("v").GetString() ?? string.Empty;
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return;
        }

        if (_hojaEntrada is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string hoja)
        {
            AvisarALaPagina("CadLink no tiene una hoja escogida: vuelve a abrir la hoja y pulsa otra vez.", fila, columna);
            return;
        }

        if (_macroCorriendo)
        {
            // Lo escrito no entra al calculo (lo tiene la macro): la pagina se vuelve a escribir entera al terminar, sin el.
            HojaEstadoText.Text = "Espera a que termine la macro para escribir datos: lo que escribiste no se tomó.";
            AvisarALaPagina(HojaEstadoText.Text, fila, columna);
            _appFirma = string.Empty;
            _hojaFirma = string.Empty;
            return;
        }

        // La celda que se toco es la «activa» para las macros que usan ActiveCell. El renglon 0 no es una celda: es un dato
        // que CadLink guarda sin celda (la c de PRODISIS de ESPECTRO (ER); CadLink.Memorias.Calculo.LibroCalculo.FilaDeDatos).
        if (fila > 0)
        {
            _celdaActivaApp = (fila, columna);
        }

        // La primera vez se hace la copia de trabajo: la hoja de la empresa no se toca. Si la copia es nueva,
        // se queda con lo ya leido y calculado de la hoja que se estaba viendo (MainWindow.Rapidez.cs).
        if (_hojaRuta is null)
        {
            var mostrada = LibroMostrado();
            var existente = CopiaDeTrabajo(_hojaEntrada);
            _hojaRuta = existente ?? NuevaCopia(_hojaEntrada);

            if (existente is null && mostrada is not null && _hojaRuta is not null)
            {
                AdoptarCalculo(mostrada, _hojaRuta);
            }
        }

        if (_hojaRuta is null)
        {
            AvisarALaPagina("No se pudo hacer la copia de trabajo de la hoja (mira el mensaje de CadLink).", fila, columna);
            return;
        }

        // Lo calcula CadLink mismo, sin Excel (MainWindow.CalculoCadLink.cs), salvo que el libro
        // este abierto en el Excel del usuario: ahi se escribe con Excel, en vivo.
        if (CalculaCadLink(_hojaRuta))
        {
            _ = EscribirSinPerderErroresAsync(_hojaRuta, hoja, fila, columna, valor);
            return;
        }

        EscribirConExcel(_hojaRuta, hoja, fila, columna, valor);
    }

    /// <summary>
    /// Lo de siempre (EscribirConTusMaterialesAsync) sin perder un error: antes la tarea se lanzaba y se olvidaba, y si fallaba no se
    /// decia nada (el usuario pulsaba «Calcular con PRODISIS» y no pasaba nada). Ahora el error va a la barra y al recuadro de la pagina.
    /// </summary>
    private async Task EscribirSinPerderErroresAsync(string ruta, string hoja, int fila, int columna, string valor)
    {
        try
        {
            await EscribirConTusMaterialesAsync(ruta, hoja, fila, columna, valor);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            HojaEstadoText.Text = "No se pudo escribir el dato: " + ex.Message;
            AvisarALaPagina(HojaEstadoText.Text + " (" + ex.GetType().Name + ")", fila, columna);
        }
    }

    /// <summary>¿Es lo que manda «Calcular con PRODISIS» o «Calcular» del cuadro de ER para el EPR (un dato del renglon 0 que calcula)?</summary>
    private static bool EsCalcularConProdisis(int fila, int columna) =>
        fila == CadLink.Memorias.Calculo.LibroCalculo.FilaDeDatos
        && CadLink.Memorias.Calculo.DatosDeHoja.DeColumna(columna)?.Nombre is CadLink.Memorias.Calculo.RespuestaEnRocaDeHoja.DatoCalcular
            or CadLink.Memorias.Calculo.RespuestaEnRocaDeHoja.DatoCalcularEpr;

    /// <summary>¿Es lo que manda el boton «Espectro para ETABS y para la revisión del cortante basal» (ER o EPR; EspectroDelCortante)?</summary>
    private static bool EsEspectroDelCortante(int fila, int columna) =>
        fila == CadLink.Memorias.Calculo.LibroCalculo.FilaDeDatos
        && CadLink.Memorias.Calculo.DatosDeHoja.DeColumna(columna)?.Nombre == CadLink.Memorias.Calculo.EspectroDelCortante.Dato;

    /// <summary>
    /// Le dice a la pagina de la hoja que lo que mando no se escribio (con el porque): el recuadro de PRODISIS lo muestra ahi, no solo
    /// en la barra de abajo. Las paginas sin recuadro de sismo no tienen a quien decirselo y no pasa nada.
    /// </summary>
    private async void AvisarALaPagina(string? error, int fila, int columna)
    {
        if (_vistaHoja?.CoreWebView2 is not { } core)
        {
            return;
        }

        var json = System.Text.Json.JsonSerializer.Serialize(new { ok = error is null, error, prodisis = EsCalcularConProdisis(fila, columna), ec = EsEspectroDelCortante(fila, columna) });

        try
        {
            await core.ExecuteScriptAsync("window.__sismo && window.__sismo.api && window.__sismo.api.respuesta && window.__sismo.api.respuesta(" + json + ")");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            // La pagina se estaba cambiando: el mensaje queda en la barra de abajo.
        }
    }

    /// <summary>Escribe el dato con Excel (que recalcula) y guarda el libro tras una pausa.</summary>
    private void EscribirConExcel(string ruta, string hoja, int fila, int columna, string valor)
    {
        // Lo que sabe el calculo de CadLink de la copia (con su turno, como GuardarCalculoAhora): la celda del boton del espectro para ETABS y
        // el cortante basal, el terreno como lo pide la hoja y FSit y FRes de PRODISIS (ronda 19).
        var tambien = new List<(int Fila, int Columna, string Valor)>();
        string? malTerreno = null;

        if (_motores.TryGetValue(ruta, out var motor))
        {
            motor.Turno.Wait();

            try
            {
                // El boton del espectro (renglon 0): con el libro en Excel se escribe su celda ahi ('CORTANTE BASAL X'!M8).
                if (EsEspectroDelCortante(fila, columna)
                    && CadLink.Memorias.Calculo.EspectroDelCortante.Celda(motor.Libro) is { } celdaEc
                    && CadLink.Memorias.Calculo.EspectroDelCortante.Opcion(valor) is { } ec)
                {
                    (hoja, fila, columna, valor) = (celdaEc.Hoja, celdaEc.Fila, celdaEc.Columna, ec);
                }

                // El tipo de terreno de ESPECTRO (ER) como lo pide la hoja («2» → «II»), y FSit y FRes de PRODISIS (R16 y S16) con el terreno
                // o la a0r nuevos: en la copia son numeros que puso CadLink, y Excel se quedaria con los del terreno de antes.
                if (fila != CadLink.Memorias.Calculo.LibroCalculo.FilaDeDatos)
                {
                    if (CadLink.Memorias.Calculo.RespuestaEnRocaDeHoja.TerrenoComoLaHoja(motor.Libro, hoja, fila, columna, valor, out malTerreno) is { } comoLaHoja)
                    {
                        valor = comoLaHoja;
                        tambien.AddRange(CadLink.Memorias.Calculo.RespuestaEnRocaDeHoja.TambienEnExcel(motor.Libro, hoja, fila, columna, valor));
                    }
                    else
                    {
                        malTerreno ??= "No se pudo escribir el tipo de terreno.";
                    }
                }
            }
            finally
            {
                motor.Turno.Release();
            }
        }

        if (malTerreno is not null)
        {
            HojaEstadoText.Text = malTerreno;
            AvisarALaPagina(HojaEstadoText.Text, fila, columna);
            return;
        }

        // Lo que CadLink guarda sin celda (renglon 0) no lo puede escribir Excel: va en la parte de CadLink del libro.
        if (fila == CadLink.Memorias.Calculo.LibroCalculo.FilaDeDatos)
        {
            HojaEstadoText.Text = EsCalcularConProdisis(fila, columna)
                ? "«Calcular con PRODISIS» lo hace CadLink, y el libro está abierto en Excel" + (_excelIntegrado is not null ? " (la vista de Excel de CadLink)" : string.Empty) +
                  ": cierra el libro en Excel (guárdalo antes si cambiaste algo ahí) y vuelve a pulsar «Calcular con PRODISIS»."
                : $"La {CadLink.Memorias.Calculo.DatosDeHoja.NombreDeCelda(fila, columna)} la guarda CadLink en tu copia del libro: " +
                  "cierra el libro en Excel (guárdalo antes si cambiaste algo ahí) y vuelve a escribirla.";
            AvisarALaPagina(HojaEstadoText.Text, fila, columna);
            return;
        }

        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            if (!ExcelMotor.Escribir(ruta, hoja, fila, columna, valor))
            {
                HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo escribir en Excel.";
                return;
            }

            foreach (var (f2, c2, v2) in tambien)
            {
                ExcelMotor.Escribir(ruta, hoja, f2, c2, v2);
            }
        }
        finally
        {
            Cursor = null;
        }

        HojaEstadoText.Text = $"● Calculado con Excel · {LibroConFormato.NombreColumna(columna)}{fila} = {valor} · se guarda solo en unos segundos";
        _hojasPorGuardar.Add(ruta);
        _timerGuardarHoja?.Stop();
        _timerGuardarHoja?.Start();
        _hojaFirma = string.Empty;
        _appClave = string.Empty;
        _ = PintarHojaAsync();

        // La memoria tambien sigue los valores nuevos, aunque todavia no se guarden.
        _firmaVivos = string.Empty;
    }

    /// <summary>
    /// Un boton de macro de la hoja: lo corre CadLink, con su interprete de VBA, sobre la copia de trabajo
    /// (MainWindow.Macros.cs). Nunca abre Excel (lo pidio el usuario: «todas las macros que vengan de Excel
    /// ... se deben adecuar para que solo se ejecuten directamente en CadLink, sin abrir pestañas de Excel»).
    /// Si algo de la macro todavia no lo hace CadLink, lo dice (que boton, que instruccion y donde) y no toca
    /// el libro. Con el libro abierto en el Excel del usuario (o en la vista de Excel de CadLink) no se corre:
    /// los dos escribirian el mismo archivo y uno perderia lo del otro; se pide cerrarlo.
    /// </summary>
    private void EjecutarBoton(string macro, string texto)
    {
        if (macro.Length == 0 || _hojaEntrada is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string hoja)
        {
            return;
        }

        var leyenda = string.IsNullOrWhiteSpace(texto) ? macro : texto.Replace('\n', ' ').Trim();

        // Los de dibujar y animar del libro de modos los hace la animacion de CadLink en la pagina (ModosHtml):
        // si alguno llega aqui (una hoja sin la animacion), se dice donde esta.
        if (MacrosDelLibro.LaHaceLaVista(macro))
        {
            HojaEstadoText.Text = $"«{leyenda}» lo hace CadLink en la animación de los modos de la hoja MODOS (sin Excel): usa sus botones ahí.";
            return;
        }

        // Las macros escriben en el libro: nunca en la hoja de la empresa, siempre en la copia.
        _hojaRuta ??= CopiaDeTrabajo(_hojaEntrada) ?? NuevaCopia(_hojaEntrada);

        if (_hojaRuta is null)
        {
            return;
        }

        if (_macroCorriendo)
        {
            HojaEstadoText.Text = "Espera a que termine la macro que está corriendo (o pulsa «Detener macro»).";
            return;
        }

        if (!CalculaCadLink(_hojaRuta))
        {
            AvisarQueNoCorrio(leyenda, macro, "el libro está abierto en Excel (en tu Excel o en la vista de Excel de CadLink)", null,
                "Cierra el libro en Excel (guárdalo antes si cambiaste algo ahí) o sal de la vista de Excel, y vuelve a pulsar el botón. " +
                "CadLink no corre la macro mientras Excel tiene el libro: los dos escribirían el mismo archivo y uno perdería lo del otro.");
            return;
        }

        // Lo que CadLink ve en el codigo antes de correr (MacrosDelLibro.Revisar): si algo no lo hace todavia, se
        // dice ahora, sin empezar.
        if (MotivoSinCadLink(_hojaRuta, macro) is { } motivo)
        {
            AvisarQueNoCorrio(leyenda, macro, motivo, null, null);
            return;
        }

        _ = CorrerEnCadLinkAsync(_hojaRuta, hoja, macro, texto);
    }

    /// <summary>
    /// La macro no se corrio (o se detuvo antes de terminar porque usa algo que CadLink todavia no hace): la barra
    /// de estado y un cuadro dicen que boton, por que, y donde (modulo, procedimiento y renglon de la macro).
    /// </summary>
    private void AvisarQueNoCorrio(string leyenda, string macro, string porque, string? donde, string? queHacer)
    {
        HojaEstadoText.Text = $"«{leyenda}» no se corrió: {porque.Split('\n')[0]}" + (string.IsNullOrEmpty(donde) ? "." : $" ({donde}).");
        MessageBox.Show(this,
            $"CadLink no pudo correr el botón «{leyenda}» (macro «{macro}»).\n\n" +
            $"Por qué: {porque}" + (string.IsNullOrEmpty(donde) ? string.Empty : $"\nEn: {donde}") + "\n\n" +
            (queHacer ?? "El libro se quedó como estaba: no se cambió nada. Esto no se manda a Excel; avísale a quien mantiene CadLink qué botón fue y lo que dice aquí."),
            "Botón «" + leyenda + "»", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void GuardarHojasEditadas()
    {
        _timerGuardarHoja?.Stop();

        var guardoExcel = false;

        foreach (var ruta in _hojasPorGuardar.ToList())
        {
            // Lo que se calculo en CadLink lo guarda CadLink (sin Excel), en segundo plano.
            if (TieneCalculoSinGuardar(ruta))
            {
                _ = GuardarCalculoAsync(ruta);
                continue;
            }

            if (ExcelMotor.Guardar(ruta))
            {
                guardoExcel = true;
                _hojasPorGuardar.Remove(ruta);
                _armador?.Olvidar(ruta);
                _armadorHojas.Olvidar(ruta);
                SincronizarSeccionesDeLibro(ruta);
                HojaEstadoText.Text = $"Guardado {DateTime.Now:HH:mm:ss}: {Path.GetFileName(ruta)}" +
                                      (_memoria is null ? string.Empty : " · la memoria ya tiene los cambios.");
            }
            else
            {
                // Excel ocupado (una macro corriendo o un cuadro abierto): se vuelve a intentar.
                HojaEstadoText.Text = "Esperando a que Excel termine para guardar…";
            }
        }

        if (_hojasPorGuardar.Count > 0)
        {
            _timerGuardarHoja?.Start();
        }

        // Solo si Excel guardo algo (lo de CadLink lo avisa Guardado): antes cada reintento de guardar, cada 2.5 s, rehacia la memoria.
        if (guardoExcel)
        {
            ProgramarVistaSiSeVe();
        }
    }

    /// <summary>Un libro elegido desde la memoria (puede ser uno propio, fuera del catalogo).</summary>
    private string? _hojaFija;
    private string? _hojaPreferida;

    /// <summary>«Editar en CadLink» en una seccion de la memoria: su libro, en la pestaña Hojas de cálculo.</summary>
    private void OnMemoriaEditarEnCadLink(object sender, RoutedEventArgs e)
    {
        if (_seccionActual?.Fuente is not { Archivo.Length: > 0 } f || _rutaMemoria is null)
        {
            return;
        }

        var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo);

        if (!File.Exists(ruta))
        {
            Estado("No se encontró el libro: " + ruta);
            return;
        }

        // La entrada: la del catálogo, o la de un libro nuevo de Plantillas/Hojas («libro:...»), o
        // una propia para un libro que no es de la empresa.
        _hojaEntrada = _panelHojas.Entrada(_seccionActual.Plantilla)
                       ?? new HojaCatalogo("propio", Path.GetFileName(ruta), "elementos", _seccionActual.Titulo, string.Empty,
                           f.Hojas.Select(h => h.Nombre).ToList(), string.Empty);
        _hojaFija = ruta;
        _hojaRuta = ruta;
        _hojaPreferida = f.Hojas.FirstOrDefault()?.Nombre;
        MarcarEnElPanel(_seccionActual.Plantilla, _hojaPreferida);
        Sheets.SelectedItem = HojasTab;
        LlenarPestanasDeHoja();
    }

    private void IniciarHojas()
    {
        _timerGuardarHoja = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _timerGuardarHoja.Tick += (_, _) => GuardarHojasEditadas();
        Closing += (_, _) =>
        {
            QuitarExcelIntegrado(recordar: false);

            // Lo calculado en CadLink que aun no se guarda, ya (no en segundo plano: CadLink se cierra).
            foreach (var ruta in _motores.Keys.ToList())
            {
                GuardarCalculoAhora(ruta);
            }

            GuardarHojasEditadas();
            ExcelMotor.Apagar();
        };

        RefrescarListaHojas();
        AgregarLibrosNuevosAlCatalogoDeLaMemoria();
        HojaEstadoText.Text = "Elige un cálculo de su apartado, a la izquierda.";
    }

    /// <summary>
    /// Vuelve a pintar el panel de la izquierda (MainWindow.Apartados.cs): busca los libros nuevos
    /// de Plantillas/Hojas y pone en verde lo que ya está en la memoria abierta, y debajo de cada
    /// cálculo sus hojas (en verde las que entran en la memoria). Se conservan lo elegido y los
    /// apartados abiertos.
    /// </summary>
    private void RefrescarListaHojas()
    {
        ArmarPanelDeHojas();
        PintarPanelDeHojas();
    }

    /// <summary>La copia de trabajo de una hoja: la de la memoria abierta, o la suelta en Documentos; o null.</summary>
    private string? CopiaDeTrabajo(HojaCatalogo entrada)
    {
        if (_memoria is not null && _rutaMemoria is not null)
        {
            var s = _memoria.Secciones.FirstOrDefault(x => x.Plantilla == entrada.Clave && x.Fuente is { Archivo.Length: > 0 });

            if (s?.Fuente is { } f)
            {
                var ruta = ArchivoMemoria.Absoluta(CarpetaMemoria, f.Archivo);
                return File.Exists(ruta) ? ruta : null;
            }

            return null;
        }

        var suelta = Path.Combine(CarpetaHojasSueltas, entrada.Archivo);
        return File.Exists(suelta) ? suelta : null;
    }

    /// <summary>El libro que se muestra: la copia de trabajo, o la hoja de la empresa si aun no hay copia.</summary>
    private string? LibroMostrado()
    {
        if (_hojaRuta is not null)
        {
            return _hojaRuta;
        }

        if (_hojaEntrada is null)
        {
            return null;
        }

        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", _hojaEntrada.Archivo);
        return File.Exists(plantilla) ? plantilla : null;
    }

    private void LlenarPestanasDeHoja()
    {
        _cargandoHojas = true;

        try
        {
            HojaPestanaCombo.Items.Clear();
            var ruta = LibroMostrado();

            if (ruta is null || _hojaEntrada is null)
            {
                HojaEstadoText.Text = "No se encontró la hoja de cálculo de la empresa. Vuelve a instalar CadLink.";
                return;
            }

            var libro = _armadorHojas.Libro(ruta, out var error);

            if (libro is null)
            {
                HojaEstadoText.Text = error ?? "No se pudo leer el libro.";
                return;
            }

            var propuestas = CatalogoMemoria.HojasPropuestas(_hojaEntrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta || CatalogoMemoria.OcultaEnCadLink(_hojaEntrada, h.Nombre))).ToList());

            foreach (var h in libro.Hojas)
            {
                // Ronda 26: las que CadLink no muestra (DATOS y MASA PARTICIPATIVA del libro de sismo) no van en el selector; en Excel siguen.
                if (CatalogoMemoria.OcultaEnCadLink(_hojaEntrada, h.Nombre) && !string.Equals(h.Nombre, _hojaPreferida, StringComparison.Ordinal))
                {
                    continue;
                }

                HojaPestanaCombo.Items.Add(new ComboBoxItem { Content = h.Oculta ? h.Nombre + "  (oculta)" : h.Nombre, Tag = h.Nombre });
            }

            var primera = _hojaPreferida ?? propuestas.FirstOrDefault();
            HojaPestanaCombo.SelectedItem = HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == primera)
                                            ?? HojaPestanaCombo.Items.Cast<ComboBoxItem>().FirstOrDefault();

            EspectrosPanel.Visibility = EspectrosDelLibro.TieneEspectros(libro) ? Visibility.Visible : Visibility.Collapsed;

            HojaEstadoText.Text = _hojaRuta is null
                ? "Esta es la hoja de la empresa, en blanco. Escribe los datos aquí mismo: CadLink hace tu copia de trabajo y calcula al momento, sin Excel. " +
                  "«Calcular aquí (Excel)» abre Excel dentro de CadLink (macros de ETABS y gráficas)."
                : $"Copia de trabajo: {_hojaRuta} · escribe los datos aquí mismo: CadLink calcula al momento.";
        }
        finally
        {
            _cargandoHojas = false;
        }

        _hojaFirma = string.Empty;

        // Con Excel a la vista, el libro elegido se abre ahi; si aun no tiene copia de trabajo,
        // se regresa a la vista (la copia se hace con «Calcular aquí»).
        if (_modoExcel && _hojaRuta is not null && GuardarYMostrarExcel(_hojaRuta))
        {
            return;
        }

        if (_excelIntegrado is not null)
        {
            QuitarExcelIntegrado(recordar: false);
        }

        _ = PintarHojaAsync();
        _ = PonerTusMaterialesAsync(LibroMostrado());
    }

    /// <summary>
    /// Manda los espectros del libro a ETABS, a SAP2000 o a los dos: los lee (con lo que Excel
    /// tenga en ese momento, si el libro esta abierto, o con lo calculado en CadLink), escribe
    /// SX.txt, SY.txt y SERVICIO.txt en la carpeta «espectros» junto al libro y los carga como
    /// funciones de espectro. Al final dice en un cuadro que se cargo en cada programa y que no
    /// (antes solo lo decia la barra de estado, y no se notaba). No usa las macros.
    /// </summary>
    private void OnEnviarEspectros(object sender, RoutedEventArgs e)
    {
        var ruta = LibroMostrado();

        if (ruta is null || _armadorHojas.Libro(ruta, out _) is not { } libro || !EspectrosDelLibro.TieneEspectros(libro))
        {
            HojaEstadoText.Text = "Este libro no trae los espectros (SISMOX, SISMOY, ESPECTROSERVICIO).";
            return;
        }

        // ETABS, SAP2000 o los dos (en ese orden).
        var destinos = EspectroDestinoCombo.SelectedIndex switch
        {
            1 => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 },
            2 => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Etabs, CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 },
            _ => new[] { CadLink.Etabs.EtabsConnection.ProgramaCsi.Etabs },
        };
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            // Lo escrito en CadLink va primero al archivo: los espectros salen con los datos de ahora.
            GuardarCalculoAhora(ruta);

            if (_armadorHojas.Libro(ruta, out _) is { } alDia)
            {
                libro = alDia;
            }

            var espectros = EspectrosAlDia(ruta, libro);

            if (espectros.Count == 0)
            {
                HojaEstadoText.Text = "Los espectros del libro están vacíos: abre el libro en Excel («Calcular en Excel») para que calcule.";
                return;
            }

            var carpeta = Path.Combine(Path.GetDirectoryName(ruta)!, "espectros");
            var archivos = EspectrosDelLibro.EscribirTxt(espectros, carpeta);
            var informe = new List<string>();
            var algunaCargada = false;

            foreach (var destino in destinos)
            {
                informe.Add(EspectrosA(destino, espectros, carpeta, destinos.Length == 1, ref algunaCargada));
            }

            // Cual espectro se mando: el que dice 'CORTANTE BASAL X'!M8 (el boton de arriba de ESPECTRO (ER); EspectroDelCortante).
            var cual = CadLink.Memorias.Calculo.EspectroDelCortante.EnElLibro(libro) is { } ec
                ? $"Espectro: {ec} ({(ec == "EPR" ? "espectro para periodo de retorno" : "espectro regional")}), el que escogiste arriba de ESPECTRO (ER) MOC 2015 (CORTANTE BASAL X, ¿ESPECTRO?).\n\n"
                : string.Empty;
            var texto = cual + string.Join("\n\n", informe) +
                        $"\n\nArchivos de texto: {string.Join(", ", archivos.Select(Path.GetFileName))} en {carpeta}." +
                        "\nLas ordenadas van en g: en el caso de espectro el factor de escala es g (9.81 m/s²)." +
                        (algunaCargada ? "\nGuarda el modelo para conservar las funciones." : string.Empty);
            HojaEstadoText.Text = texto.Replace("\n\n", " · ").Replace('\n', ' ');
            MessageBox.Show(this, texto, "Espectros a " + string.Join(" y ", destinos.Select(d => d == CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS")),
                MessageBoxButton.OK, algunaCargada ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HojaEstadoText.Text = "No se pudieron escribir los archivos: " + ex.Message;
        }
        catch (Exception ex)
        {
            // Leer el libro o Excel no debe tirar CadLink: se informa y ya.
            HojaEstadoText.Text = "No se pudieron mandar los espectros: " + ex.Message;
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>Los espectros del libro con lo que Excel tenga ahora (si esta abierto) o con lo calculado en CadLink.</summary>
    private static List<EspectroDelLibro> EspectrosAlDia(string ruta, LibroConFormato libro) =>
        EspectrosDelLibro.Leer(libro, (hoja, rango) =>
        {
            var pedido = new PedidoEnVivo(ruta, hoja, rango);
            var leidos = ExcelEnVivo.Leer(new[] { pedido }, out _, out _);
            return leidos.TryGetValue(ArmadorMemoria.ClaveVivo(ruta, hoja, rango), out var v) ? v : null;
        });

    /// <summary>
    /// «TXT de espectros» (ronda 26): lo que hacia el boton «GENERAR TXT ESPECTROS» de la hoja DATOS, que CadLink ya no muestra: escribe
    /// SX.txt, SY.txt y SERVICIO.txt (periodo, tabulador, ordenada en g) en la carpeta «espectros» junto al libro, sin mandarlos a nadie.
    /// </summary>
    private void OnGenerarTxtEspectros(object sender, RoutedEventArgs e)
    {
        var ruta = LibroMostrado();

        if (ruta is null || _armadorHojas.Libro(ruta, out _) is not { } libro || !EspectrosDelLibro.TieneEspectros(libro))
        {
            HojaEstadoText.Text = "Este libro no trae los espectros (SISMOX, SISMOY, ESPECTROSERVICIO).";
            return;
        }

        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            GuardarCalculoAhora(ruta);

            if (_armadorHojas.Libro(ruta, out _) is { } alDia)
            {
                libro = alDia;
            }

            var espectros = EspectrosAlDia(ruta, libro);

            if (espectros.Count == 0)
            {
                HojaEstadoText.Text = "Los espectros del libro están vacíos: abre el libro en Excel («Calcular en Excel») para que calcule.";
                return;
            }

            var carpeta = Path.Combine(Path.GetDirectoryName(ruta)!, "espectros");
            var archivos = EspectrosDelLibro.EscribirTxt(espectros, carpeta);
            HojaEstadoText.Text = $"Espectros en texto (lo de «GENERAR TXT ESPECTROS»): {string.Join(", ", archivos.Select(Path.GetFileName))} en {carpeta}. Las ordenadas van en g.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HojaEstadoText.Text = "No se pudieron escribir los archivos: " + ex.Message;
        }
        catch (Exception ex)
        {
            // Leer el libro o Excel no debe tirar CadLink: se informa y ya.
            HojaEstadoText.Text = "No se pudieron escribir los espectros: " + ex.Message;
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>
    /// Carga los espectros en un programa y dice cómo le fue (para el cuadro del final). Si el
    /// modelo está bloqueado (ya se corrió el análisis), el programa no deja cambiar las
    /// funciones: se pregunta antes de desbloquearlo, porque así se borran los resultados.
    /// </summary>
    private string EspectrosA(CadLink.Etabs.EtabsConnection.ProgramaCsi destino, List<EspectroDelLibro> espectros, string carpeta,
        bool conDetalle, ref bool algunaCargada)
    {
        var nombre = destino == CadLink.Etabs.EtabsConnection.ProgramaCsi.Sap2000 ? "SAP2000" : "ETABS";

        try
        {
            using var cx = new CadLink.Etabs.EtabsConnection { Destino = destino };
            cx.Conectar();

            if (CadLink.Etabs.EspectrosCsi.Bloqueado(cx) == true)
            {
                if (MessageBox.Show(this,
                        $"{nombre}: el modelo está bloqueado (ya se corrió el análisis) y así no deja cambiar las funciones de espectro.\n\n" +
                        $"¿Desbloquearlo para cargar los espectros? {nombre} borra los resultados del análisis; después vuelve a correrlo (F5).",
                        "Espectros a " + nombre, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return $"{nombre}: no se cargó nada (el modelo sigue bloqueado).";
                }

                if (!CadLink.Etabs.EspectrosCsi.Desbloquear(cx))
                {
                    return $"{nombre}: no se pudo desbloquear el modelo; desbloquéalo en {nombre} (candado) e intenta de nuevo.";
                }
            }

            var resultados = CadLink.Etabs.EspectrosCsi.Enviar(cx, espectros.Select(x =>
                (x.Nombre, x.Periodos, x.Ordenadas, (string?)Path.Combine(carpeta, x.Archivo + ".txt"))));
            algunaCargada |= resultados.Any(r => r.Ok);
            return $"{nombre} ({cx.Modelo}):\n" +
                   string.Join("\n", resultados.Select(r => $"  {r.Funcion}: {(r.Ok ? "cargada" : "NO se cargó")}, {r.Mensaje}"));
        }
        catch (CadLink.Etabs.EtabsException ex)
        {
            // Sin el programa abierto el mensaje es largo (los intentos de conexion): con los dos
            // programas basta el primer renglon; con uno solo va el detalle, para saber que paso.
            var detalle = conDetalle
                ? (ex.Message.Length > 1500 ? ex.Message[..1500] + "…" : ex.Message)
                : ex.Message.Split('\n')[0].Trim();
            return $"{nombre}: no se pudo conectar (¿está abierto, con el modelo?).\n{detalle}";
        }
        catch (Exception ex)
        {
            // Lo que responda ETABS o SAP2000 no debe tirar CadLink: se informa y ya.
            return $"{nombre}: no se pudieron cargar los espectros: {ex.Message} " +
                   $"(los archivos de texto sí quedaron; en {nombre}: Define > Functions > Response Spectrum > From File).";
        }
    }

    private void OnHojaPestanaElegida(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoHojas)
        {
            return;
        }

        // La hoja elegida a mano (o desde la lista de la app) es a la que se vuelve al regresar a
        // la pestaña, y el panel marca su elemento (MainWindow.Apartados.cs).
        if ((HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is string elegida)
        {
            _hojaPreferida = elegida;
            SeguirHojaEnElPanel(elegida);
        }

        if (_excelIntegrado is not null && _hojaRuta is not null && (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is string h)
        {
            ExcelMotor.ActivarHoja(_hojaRuta, h);
            return;
        }

        _hojaFirma = string.Empty;
        _ = PintarHojaAsync();
    }

    private void OnHojaCalcular(object sender, RoutedEventArgs e)
    {
        if (_hojaEntrada is null)
        {
            HojaEstadoText.Text = "Elige primero una hoja de la lista.";
            return;
        }

        _hojaRuta ??= CopiaDeTrabajo(_hojaEntrada) ?? NuevaCopia(_hojaEntrada);

        if (_hojaRuta is null)
        {
            return;
        }

        // Excel dentro de CadLink; sin Excel instalado, como antes (en su ventana). Lo que se
        // calculo en CadLink se guarda antes, para que Excel lo abra con eso.
        GuardarCalculoAhora(_hojaRuta);

        if (!MostrarExcelIntegrado())
        {
            AbrirHojaEnExcel(_hojaRuta);
        }
    }

    // ---------------------------------------------------------------- Excel integrado

    private ExcelIntegrado? _excelIntegrado;
    private bool _excelDelUsuario;

    /// <summary>Se esta mostrando Excel (y no la vista); se recuerda al cambiar de pestaña.</summary>
    private bool _modoExcel;

    /// <summary>
    /// Pone el Excel de la copia de trabajo dentro de la pestaña, en lugar de la vista. Ahi se
    /// calcula, se ven las graficas y se pulsan los botones de las macros como en Excel.
    /// </summary>
    private bool MostrarExcelIntegrado()
    {
        if (_hojaRuta is null || !ExcelMotor.HayExcel)
        {
            return false;
        }

        var hoja = (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        Cursor = System.Windows.Input.Cursors.Wait;

        try
        {
            var hwnd = ExcelMotor.Integrar(_hojaRuta, hoja, out var delUsuario);

            if (hwnd == IntPtr.Zero)
            {
                HojaEstadoText.Text = ExcelMotor.Error ?? "No se pudo mostrar Excel aquí.";
                return false;
            }

            if (_excelIntegrado is null || _excelIntegrado.VentanaExcel != hwnd)
            {
                // Excel tiene una ventana por libro: la del libro anterior se esconde.
                _excelIntegrado?.Soltar(ocultar: true);
                _excelIntegrado = new ExcelIntegrado(hwnd);
            }

            VentanasDeExcel.OcultarOtras(hwnd);

            _excelDelUsuario = delUsuario;
            HojaVistaHost.Child = _excelIntegrado;
            _modoExcel = true;

            // El boton regresa a lo que se estaba viendo: la app o la hoja como sale en la memoria.
            var regreso = _modoApp ? "Volver a la app" : "Vista para la memoria";
            HojaVistaButton.Content = regreso;
            HojaVistaButton.Visibility = Visibility.Visible;
            HojaEstadoText.Text = $"Excel dentro de CadLink: {Path.GetFileName(_hojaRuta)}. Escribe, usa las macros y mira las gráficas aquí; " +
                                  $"«{regreso}» guarda el libro y regresa.";
            return true;
        }
        finally
        {
            Cursor = null;
        }
    }

    /// <summary>Saca Excel de la pestaña: guarda el libro, esconde el Excel del motor y regresa la vista.</summary>
    private void QuitarExcelIntegrado(bool recordar)
    {
        if (_excelIntegrado is null)
        {
            _modoExcel = recordar && _modoExcel;
            return;
        }

        if (_hojaRuta is not null && ExcelMotor.Guardar(_hojaRuta))
        {
            _armador?.Olvidar(_hojaRuta);
            _armadorHojas.Olvidar(_hojaRuta);
            SincronizarSeccionesDeLibro(_hojaRuta);
        }

        _excelIntegrado.Soltar();

        if (ReferenceEquals(HojaVistaHost.Child, _excelIntegrado))
        {
            HojaVistaHost.Child = _vistaHoja;
        }

        _excelIntegrado = null;
        ExcelMotor.Esconder(_excelDelUsuario);
        _modoExcel = recordar;
        HojaVistaButton.Visibility = Visibility.Collapsed;
    }

    private void OnHojaVerVista(object sender, RoutedEventArgs e)
    {
        QuitarExcelIntegrado(recordar: false);
        _hojaFirma = string.Empty;
        _appFirma = string.Empty;
        _appClave = string.Empty;
        _ = PintarHojaAsync();
    }

    private void OnHojaCopiaNueva(object sender, RoutedEventArgs e)
    {
        if (_hojaEntrada is null)
        {
            HojaEstadoText.Text = "Elige primero una hoja de la lista.";
            return;
        }

        var ruta = NuevaCopia(_hojaEntrada);

        if (ruta is not null)
        {
            _hojaRuta = ruta;
            AbrirHojaEnExcel(ruta);
        }
    }

    /// <summary>
    /// Una copia nueva de la hoja de la empresa: en la memoria abierta (y su seccion), o en
    /// Documentos\CadLink\Hojas de cálculo. Devuelve su ruta, o null.
    /// </summary>
    private string? NuevaCopia(HojaCatalogo entrada)
    {
        var plantilla = Path.Combine(CarpetaPlantillas, "Hojas", entrada.Archivo);

        if (!File.Exists(plantilla))
        {
            MessageBox.Show(this, $"No se encontró la hoja de cálculo de la empresa:\n{plantilla}\n\nVuelve a instalar CadLink.",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }

        try
        {
            if (_memoria is not null && _rutaMemoria is not null)
            {
                // Mismo camino que «Agregar hoja» de la memoria: copia en hojas\ y seccion en su lugar.
                var antes = _memoria.Secciones.Where(s => s.Fuente is not null).Select(s => s.Fuente!.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
                AgregarLibro(plantilla, entrada, entrada.Capitulo, entrada.Titulo);
                var nueva = _memoria.Secciones.Select(s => s.Fuente?.Archivo).FirstOrDefault(a => a is not null && !antes.Contains(a));
                return nueva is null ? CopiaDeTrabajo(entrada) : ArchivoMemoria.Absoluta(CarpetaMemoria, nueva);
            }

            Directory.CreateDirectory(CarpetaHojasSueltas);
            var nombre = Path.GetFileNameWithoutExtension(entrada.Archivo);
            var ext = Path.GetExtension(entrada.Archivo);
            var destino = Path.Combine(CarpetaHojasSueltas, nombre + ext);

            for (var n = 2; File.Exists(destino); n++)
            {
                destino = Path.Combine(CarpetaHojasSueltas, $"{nombre} ({n}){ext}");
            }

            File.Copy(plantilla, destino);
            File.SetAttributes(destino, File.GetAttributes(destino) & ~FileAttributes.ReadOnly);
            return destino;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo copiar la hoja:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }

    private void AbrirHojaEnExcel(string ruta)
    {
        // Lo calculado en CadLink va al archivo antes de que Excel lo abra.
        GuardarCalculoAhora(ruta);

        try
        {
            ExcelEnVivo.Abrir(ruta);
            HojaEstadoText.Text = $"Calculando en Excel: {ruta}. Lo que escribas ahí se ve aquí en uno o dos segundos." +
                                  (_memoria is null ? " (Sin memoria abierta: la copia está en Documentos\\CadLink.)" : " La hoja ya está en la memoria.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            HojaEstadoText.Text = "No se pudo abrir Excel: " + ex.Message;
        }

        // Si la copia se agrego a la memoria, el libro se pone en verde.
        RefrescarListaHojas();
        LlenarPestanasDeHoja();
    }

    private void OnHojaExportar(object sender, RoutedEventArgs e)
    {
        var ruta = _hojaRuta;

        if (ruta is null || !File.Exists(ruta))
        {
            HojaEstadoText.Text = "Todavía no hay copia de trabajo de esta hoja: pulsa «Calcular en Excel».";
            return;
        }

        // Lo capturado en el Excel de dentro de CadLink (o calculado en CadLink) se guarda antes
        // de copiar: el libro sale con el formato con que lo subio la empresa y los datos de ahora.
        if (_excelIntegrado is not null)
        {
            ExcelMotor.Guardar(ruta);
        }

        GuardarCalculoAhora(ruta);

        ExcelEnVivo.Leer(new[] { new PedidoEnVivo(ruta, string.Empty, new RangoCeldas(1, 1, 1, 1)) }, out _, out var sinGuardar);

        if (sinGuardar.Count > 0
            && MessageBox.Show(this, "El libro tiene cambios sin guardar en Excel. La copia lleva lo último que se guardó.\n¿Continuar? (Mejor: guarda en Excel con Ctrl+G.)",
                AppInfo.ProductName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "Exportar la hoja de cálculo a Excel",
            FileName = Path.GetFileName(ruta),
            Filter = Path.GetExtension(ruta).Equals(".xlsm", StringComparison.OrdinalIgnoreCase)
                ? "Libro de Excel con macros (*.xlsm)|*.xlsm"
                : "Libro de Excel (*.xlsx)|*.xlsx",
        };

        if (dlg.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            using (var de = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var a = new FileStream(dlg.FileName, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                de.CopyTo(a);
            }

            HojaEstadoText.Text = "Exportado: " + dlg.FileName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo exportar:\n" + ex.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Cada vuelta del reloj de Excel en vivo, mientras se mira esta pestaña.</summary>
    private void RevisarHojaEnVivo()
    {
        if (!ReferenceEquals(Sheets.SelectedItem, HojasTab) || WindowState == WindowState.Minimized || LibroMostrado() is null)
        {
            return;
        }

        _ = PintarHojaAsync();
    }

    /// <summary>Los dibujos ya hechos de la ultima hoja (no cambian al escribir en las celdas).</summary>
    private string _dibujosFirma = string.Empty;
    private List<(ImagenDeHoja Dibujo, string Src)> _dibujos = new();

    /// <summary>
    /// Las imagenes y dibujos de Excel de la hoja, para verla como en Excel: las imagenes salen
    /// del libro; las formas (cuadros de texto con formulas, croquis) las dibuja Excel. Las que
    /// Excel no dibuja (no hay Excel en la PC, o no la dio) las dibuja CadLink en SVG
    /// (CadLink.Memorias.Excel.DibujosDeHoja), en el lugar de su ancla, con los textos ligados que
    /// guardo el libro. Se rehacen solo si cambia el libro guardado o la hoja.
    /// </summary>
    private List<(ImagenDeHoja Dibujo, string Src)> DibujosDeHoja(string ruta, string nombreHoja, FileInfo fi)
    {
        var firma = $"{ruta}|{nombreHoja}|{fi.LastWriteTimeUtc.Ticks}|{fi.Length}";

        if (firma == _dibujosFirma)
        {
            return _dibujos;
        }

        var res = new List<(ImagenDeHoja, string)>();

        try
        {
            if (ImagenesDeHoja.Leer(ruta).TryGetValue(nombreHoja, out var lista))
            {
                var formas = lista.Where(d => d.EsForma).Select(d => d.Nombre).ToHashSet(StringComparer.Ordinal);
                var deExcel = formas.Count > 0 && ExcelMotor.HayExcel
                    ? ExcelMotor.ImagenesDeFormas(ruta, nombreHoja, formas)
                    : new Dictionary<string, byte[]>();

                // Lo que Excel no dio, de CadLink: una por ancla, en el orden del dibujo (si dos formas se
                // llaman igual, la primera toma la primera).
                var libro = formas.Any(f => !deExcel.ContainsKey(f)) ? _armadorHojas.Libro(ruta, out _) : null;
                var propios = libro is null
                    ? new List<(ImagenDeHoja Dibujo, string Src)>()
                    : global::CadLink.Memorias.Excel.DibujosDeHoja.ParaLaVista(libro, nombreHoja);

                foreach (var d in lista)
                {
                    if (d.Contenido is { } bytes && d.Tipo is { } tipo)
                    {
                        res.Add((d, $"data:{tipo};base64,{Convert.ToBase64String(bytes)}"));
                    }
                    else if (deExcel.TryGetValue(d.Nombre, out var png))
                    {
                        res.Add((d, "data:image/png;base64," + Convert.ToBase64String(png)));
                    }
                    else
                    {
                        var i = propios.FindIndex(p => p.Dibujo.Nombre == d.Nombre);

                        if (i >= 0)
                        {
                            res.Add(propios[i]);
                            propios.RemoveAt(i);
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return _dibujos;
        }

        _dibujosFirma = firma;
        _dibujos = res;
        return res;
    }

    /// <summary>Se pidio pintar mientras se pintaba (otro dato, el reloj): se pinta otra vez al terminar.</summary>
    private bool _pintarOtraVez;

    private async Task PintarHojaAsync()
    {
        // Mientras corre un boton la vista no se rehace (el libro es de la macro y lo que se pintara seria de antes): se pinta una
        // vez al terminar, con lo guardado (CorrerEnCadLinkAsync). Antes, el reloj de la vista empezaba a pintar con el libro de
        // antes de la macro y, al terminar, ese pintado viejo iba primero y el guardado esperaba detras.
        if (_botonCorriendo)
        {
            return;
        }

        var ruta = LibroMostrado();

        if (_pintandoHoja)
        {
            // Antes se perdia: el resultado del segundo dato tardaba hasta la vuelta del reloj (1.5 s).
            _pintarOtraVez = true;
            return;
        }

        if (ruta is null || (HojaPestanaCombo.SelectedItem as ComboBoxItem)?.Tag is not string nombreHoja)
        {
            return;
        }

        _pintandoHoja = true;

        try
        {
            // Como app (como MDOC Viento): MainWindow.CalculoCadLink.cs. Un libro que CadLink no
            // pudo leer se ve como hoja.
            if (_modoApp && await PintarAppAsync(ruta, nombreHoja))
            {
                return;
            }

            // Se vuelve a pedir el libro: si se guardo en Excel, la cache lo relee.
            var libro = _armadorHojas.Libro(ruta, out var error);
            var hoja = libro?.Hoja(nombreHoja);

            if (libro is null || hoja is null)
            {
                HojaEstadoText.Text = error ?? $"El libro no tiene la hoja «{nombreHoja}».";
                return;
            }

            // Todo lo que se imprime, y hasta donde llegan los botones y los dibujos.
            List<BotonMacro>? botonesVista = null;

            try
            {
                BotonesMacro.Leer(ruta).TryGetValue(hoja.Nombre, out botonesVista);
            }
            catch (IOException)
            {
            }

            var rango = TablaDeHoja.RangoDeVista(libro, hoja, botonesVista, DibujosDeHoja(ruta, hoja.Nombre, new FileInfo(ruta)).Select(d => d.Dibujo))
                        ?? default;
            var vivos = (IReadOnlyDictionary<(int Fila, int Columna), object?>?)null;

            var calculadoEnCadLink = false;

            if (rango != default && _hojaRuta is not null)
            {
                // Lo que se escribio en CadLink y aun no se guarda: los valores los da su calculo.
                if (TieneCalculoSinGuardar(ruta) && await ValoresDeCadLinkAsync(ruta, hoja.Nombre, rango) is { } calculados)
                {
                    vivos = calculados;
                    calculadoEnCadLink = true;
                }
                else
                {
                    var pedido = new PedidoEnVivo(ruta, hoja.Nombre, rango);
                    var leidos = ExcelEnVivo.Leer(new[] { pedido }, out _, out _);
                    leidos.TryGetValue(ArmadorMemoria.ClaveVivo(ruta, hoja.Nombre, rango), out vivos);
                }
            }

            var fi = new FileInfo(ruta);
            var firma = $"{nombreHoja}|{fi.LastWriteTimeUtc.Ticks}|{fi.Length}|" +
                        Firma(vivos is null ? null : new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>> { ["v"] = vivos });

            if (firma == _hojaFirma)
            {
                return;
            }

            _hojaFirma = firma;
            var oscuro = Tema.Oscuro;
            var titulo = $"{Path.GetFileName(ruta)} — {hoja.Nombre}";
            var destino = Path.Combine(Path.GetDirectoryName(RutaVista())!, "hoja.html");
            var dibujos = DibujosDeHoja(ruta, hoja.Nombre, fi);

            await Task.Run(() =>
            {
                List<BotonMacro>? botones = null;

                try
                {
                    BotonesMacro.Leer(ruta).TryGetValue(hoja.Nombre, out botones);
                }
                catch (IOException)
                {
                }

                var tabla = rango == default ? null : TablaDeHoja.Extraer(libro, hoja, rango, vivos);
                var aviso = tabla is { FormulasSinValor: > 0 } && vivos is null
                    ? "Esta hoja no trae resultados guardados: escribe cualquier dato (o pulsa «Calcular en Excel») y Excel los calcula."
                    : null;
                File.WriteAllText(destino, GeneradorHtml.Hoja(tabla, titulo, aviso, oscuro, editable: true, botones: botones, dibujos: dibujos), new UTF8Encoding(false));
            });

            if (await AsegurarVistaHojaAsync() && _vistaHoja?.CoreWebView2 is { } core)
            {
                try
                {
                    var pos = (await core.ExecuteScriptAsync("window.scrollX + ',' + window.scrollY")).Trim('"');
                    _hojaScroll = System.Text.RegularExpressions.Regex.IsMatch(pos, @"^[0-9.]+,[0-9.]+$") ? pos : "0,0";
                }
                catch (InvalidOperationException)
                {
                    _hojaScroll = "0,0";
                }

                core.Navigate(new Uri(destino).AbsoluteUri + "?v=" + (++_vueltaVista).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (vivos is not null && !calculadoEnCadLink)
            {
                HojaEstadoText.Text = $"● En vivo con Excel: {Path.GetFileName(ruta)} · hoja «{hoja.Nombre}».";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException)
        {
            HojaEstadoText.Text = "No se pudo mostrar la hoja: " + ex.Message;
        }
        finally
        {
            _pintandoHoja = false;

            if (_pintarOtraVez)
            {
                _pintarOtraVez = false;
                _ = PintarHojaAsync();
            }
        }
    }

    private async Task<bool> AsegurarVistaHojaAsync()
    {
        if (_vistaHoja?.CoreWebView2 is not null)
        {
            return true;
        }

        if (_hojaSinWebView)
        {
            return false;
        }

        try
        {
            var wv = new WebView2();

            if (_excelIntegrado is null)
            {
                HojaVistaHost.Child = wv;
            }
            await wv.EnsureCoreWebView2Async(await EntornoWebAsync());
            wv.CoreWebView2.Settings.AreDevToolsEnabled = false;
            wv.CoreWebView2.Settings.IsStatusBarEnabled = false;

            // Al recargar se vuelve a donde se estaba: si no, la hoja brincaria al inicio cada
            // vez que Excel cambia un numero.
            wv.CoreWebView2.NavigationCompleted += async (_, _) =>
            {
                try
                {
                    await wv.CoreWebView2.ExecuteScriptAsync($"window.scrollTo({_hojaScroll})");
                }
                catch (InvalidOperationException)
                {
                }
            };
            // Lo que se escribe en una celda de la hoja llega aqui y se manda a Excel.
            wv.CoreWebView2.WebMessageReceived += OnHojaCeldaEditada;
            _vistaHoja = wv;
            return true;
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _hojaSinWebView = true;
            HojaVistaHost.Child = new TextBlock
            {
                Margin = new Thickness(20),
                TextWrapping = TextWrapping.Wrap,
                Text = "Para ver la hoja aquí hace falta el «Microsoft Edge WebView2 Runtime» (viene con Windows 10 y 11). " +
                       "Mientras tanto se calcula igual en Excel con «Calcular en Excel».",
            };
            return false;
        }
    }
}
