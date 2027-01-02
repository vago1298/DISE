using System.IO;
using System.Windows;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Salida;

namespace CadLink.App;

/// <summary>
/// Las hojas de calculo se calculan dentro de CadLink, sin Excel, como MDOC Viento.
/// </summary>
/// <remarks>
/// <para>
/// Antes, escribir un dato en la vista de la hoja lo mandaba a Excel (escondido) y Excel
/// recalculaba. Ahora lo calcula CadLink con las formulas del libro (CadLink.Memorias.Calculo):
/// el resultado sale al momento, sin abrir Excel, y unos segundos despues se guarda en el
/// archivo cambiando solo esas celdas. El libro conserva su formato, sus macros y sus botones,
/// asi que «Exportar a Excel» lo entrega como lo subio la empresa. El guardado va en segundo plano
/// y un dato nuevo no lo espera: lo deja para la siguiente pausa (MainWindow.Rapidez.cs).
/// </para>
/// <para>
/// Sigue haciendolo Excel cuando el libro esta abierto en el Excel del usuario (para no pisar lo
/// que tenga sin guardar), cuando se usa «Calcular aquí (Excel)» y para las macros (las de ETABS
/// y las de los botones). Antes de que Excel tome el libro, lo calculado en CadLink se guarda;
/// y si el Excel escondido de CadLink lo tenia abierto (para las imagenes de la memoria), se
/// cierra primero para que no guarde encima una version vieja.
/// </para>
/// <para>
/// Si un libro usa una funcion que CadLink no calcula (uno nuevo, por ejemplo), ese libro se
/// sigue calculando con Excel y se avisa cual funcion falta.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private sealed class MotorDeLibro
    {
        public MotorDeLibro(LibroCalculo libro, DateTime fecha, long tamano)
        {
            Libro = libro;
            Fecha = fecha;
            Tamano = tamano;
        }

        public LibroCalculo Libro { get; }

        public DateTime Fecha { get; set; }

        public long Tamano { get; set; }

        /// <summary>Una cosa a la vez: escribir, leer valores o guardar (las dos ultimas en segundo plano).</summary>
        public SemaphoreSlim Turno { get; } = new(1, 1);

        /// <summary>El guardado en segundo plano que esta corriendo, o null: un dato nuevo lo cancela y no lo espera.</summary>
        public CancellationTokenSource? Guardando { get; set; }
    }

    private readonly Dictionary<string, MotorDeLibro> _motores = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Lo calcula CadLink si el libro no esta abierto en el Excel del usuario (ahi lo que se
    /// escribe va a Excel, en vivo, como antes) ni a la vista en el Excel integrado.
    /// </summary>
    private bool CalculaCadLink(string ruta)
    {
        if (_excelIntegrado is not null)
        {
            return false;
        }

        if (ExcelMotor.LoTiene(ruta))
        {
            return true;
        }

        return ExcelEnVivo.LibroAbierto(ruta) is null;
    }

    private bool TieneCalculoSinGuardar(string ruta) => _motores.TryGetValue(ruta, out var m) && m.Libro.HayCambios;

    /// <summary>Los libros que se estan leyendo: dos datos seguidos esperan la misma lectura (si no, el segundo borraria el primero).</summary>
    private readonly Dictionary<string, Task<MotorDeLibro?>> _leyendoMotor = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>El calculo del libro, leido del archivo (otra vez si Excel lo cambio y no hay nada pendiente).</summary>
    private Task<MotorDeLibro?> MotorAsync(string ruta)
    {
        var fi = new FileInfo(ruta);

        if (_motores.TryGetValue(ruta, out var m) && (m.Libro.HayCambios || (m.Fecha == fi.LastWriteTimeUtc && m.Tamano == fi.Length)))
        {
            return Task.FromResult<MotorDeLibro?>(m);
        }

        if (_leyendoMotor.TryGetValue(ruta, out var enCurso))
        {
            return enCurso;
        }

        var tarea = LeerMotorAsync(ruta, fi.LastWriteTimeUtc, fi.Length);
        _leyendoMotor[ruta] = tarea;
        return tarea;
    }

    private async Task<MotorDeLibro?> LeerMotorAsync(string ruta, DateTime fecha, long tamano)
    {
        HojaEstadoText.Text = "Preparando el cálculo en CadLink…";

        try
        {
            var libro = await Task.Run(() => LibroCalculo.Abrir(ruta));
            var m = new MotorDeLibro(libro, fecha, tamano);
            _motores[ruta] = m;
            return m;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException or InvalidOperationException)
        {
            HojaEstadoText.Text = "CadLink no pudo leer el libro para calcularlo (" + ex.Message + "); se calcula con Excel.";
            return null;
        }
        finally
        {
            _leyendoMotor.Remove(ruta);
        }
    }

    /// <summary>
    /// Antes de que CadLink guarde su calculo: si el Excel escondido de las imagenes de la memoria tiene el libro abierto, lo cierra SIN
    /// guardar (lo que vale es lo de CadLink; a ese Excel solo se le piden imagenes). Con el libro abierto ahi el guardado fallaba («¿está
    /// abierto en Excel?»), se reintentaba cada 2.5 s y la memoria, que volvia a pedir imagenes, lo volvia a abrir: el bucle de la ronda 24.
    /// </summary>
    private static void SoltarDelExcelEscondido(string ruta)
    {
        if (ExcelMotor.LoTiene(ruta))
        {
            ExcelMotor.Soltar(ruta, guardar: false);
        }
    }

    /// <summary>Un dato escrito en la vista de la hoja: lo calcula CadLink y se ve al momento.</summary>
    private async Task EscribirEnCadLinkAsync(string ruta, string hoja, int fila, int columna, string valor)
    {
        // Un dato del usuario: las imagenes de la memoria vuelven a tener sus reintentos.
        _reintentosDeImagenes = 0;

        // Si el Excel escondido de CadLink tenia el libro abierto (por las imagenes de la
        // memoria), se cierra guardando: asi no guarda despues encima de lo calculado aqui.
        if (ExcelMotor.LoTiene(ruta) && !TieneCalculoSinGuardar(ruta))
        {
            ExcelMotor.Soltar(ruta);
        }

        var m = await MotorAsync(ruta);

        // Un dato de CadLink sin celda (renglon 0: «Calcular con PRODISIS», la c...) solo lo escribe CadLink: con Excel no se puede.
        // Aunque CadLink no calcule todo el libro se escribe: PRODISIS solo necesita la longitud y la latitud, y las formulas que CadLink
        // no lee se quedan con el valor que guardo Excel (antes se bloqueaba y el usuario veia «no calcula todo este libro ()»).
        var soloDato = fila == LibroCalculo.FilaDeDatos && m is not null && !m.Libro.CalculaTodo;

        if (fila == LibroCalculo.FilaDeDatos && m is null)
        {
            HojaEstadoText.Text = "CadLink no pudo leer tu copia del libro (" + Path.GetFileName(ruta) + ") para escribir el dato: ¿está abierta o bloqueada en otro programa?";
            AvisarALaPagina(HojaEstadoText.Text, fila, columna);
            return;
        }

        if (m is null)
        {
            EscribirConExcel(ruta, hoja, fila, columna, valor);
            return;
        }

        if (!m.Libro.CalculaTodo && !soloDato)
        {
            // Un libro con funciones que CadLink no conoce: lo sigue calculando Excel.
            EscribirConExcel(ruta, hoja, fila, columna, valor);
            HojaEstadoText.Text += " · CadLink aún no calcula: " + LoQueNoCalcula(m.Libro) + ".";
            return;
        }

        // Si se esta guardando el libro, el guardado se deja para la siguiente pausa: el dato no lo espera.
        m.Guardando?.Cancel();
        var desde = Environment.TickCount64;
        string? error = null;
        var ok = await Task.Run(() =>
        {
            m.Turno.Wait();

            try
            {
                return m.Libro.Escribir(hoja, fila, columna, valor, out error);
            }
            finally
            {
                m.Turno.Release();
            }
        });

        if (!ok)
        {
            HojaEstadoText.Text = error ?? "No se pudo escribir el dato.";
            AvisarALaPagina(HojaEstadoText.Text, fila, columna);
            return;
        }

        HojaEstadoText.Text = $"● Calculado en CadLink · {DatosDeHoja.NombreDeCelda(fila, columna)} = {valor} · se guarda solo en unos segundos";

        // Como en Excel, la macro de la hoja que se cambio (Worksheet_Change), si la tiene. Un dato de CadLink sin celda (renglon 0,
        // LibroCalculo.FilaDeDatos) no es un cambio de la hoja.
        if (fila != LibroCalculo.FilaDeDatos)
        {
            await EventoDeHojaAsync(ruta, hoja, fila, columna);
        }

        _hojasPorGuardar.Add(ruta);
        _timerGuardarHoja?.Stop();
        _timerGuardarHoja?.Start();

        // La memoria espera a que se termine de escribir para rehacer sus imagenes.
        _ultimoCambioVivos = DateTime.Now;
        _hojaFirma = string.Empty;
        _firmaVivos = string.Empty;
        await PintarHojaAsync();

        // La pagina deja de esperar aunque su estado no haya cambiado (si no, «Calcular con PRODISIS» se quedaba en «Calculando…»).
        if (fila == LibroCalculo.FilaDeDatos)
        {
            AvisarALaPagina(null, fila, columna);
        }

        if (soloDato)
        {
            HojaEstadoText.Text += " · Ojo: estas fórmulas de tu copia CadLink aún no las calcula y se quedan con el valor de Excel: " + LoQueNoCalcula(m.Libro) + ".";
        }

        // Lo que tardo, para saber que libro o que dato se siente lento (docs/memorias-de-calculo.md).
        if (HojaEstadoText.Text.StartsWith("● Calculado en CadLink", StringComparison.Ordinal))
        {
            HojaEstadoText.Text = $"● Calculado en CadLink en {(Environment.TickCount64 - desde) / 1000.0:0.00} s · {DatosDeHoja.NombreDeCelda(fila, columna)} = {valor} · se guarda solo en unos segundos";
        }
    }

    /// <summary>Lo que CadLink no calcula de un libro: las funciones que no conoce y las formulas que no pudo leer (con su celda).</summary>
    private static string LoQueNoCalcula(LibroCalculo libro) =>
        string.Join("; ", libro.NoSoportadas.Take(6).Concat(libro.Invalidas.Take(4))) is { Length: > 0 } t ? t : "sin detalle";

    /// <summary>Los valores de un rango calculados por CadLink, o null si no hay calculo de ese libro.</summary>
    private async Task<IReadOnlyDictionary<(int Fila, int Columna), object?>?> ValoresDeCadLinkAsync(string ruta, string hoja, RangoCeldas rango)
    {
        if (!_motores.TryGetValue(ruta, out var m))
        {
            return null;
        }

        try
        {
            return await Task.Run(() =>
            {
                m.Turno.Wait();

                try
                {
                    return (IReadOnlyDictionary<(int Fila, int Columna), object?>)m.Libro.Valores(hoja, rango);
                }
                finally
                {
                    m.Turno.Release();
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            HojaEstadoText.Text = ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Guarda en el archivo lo calculado en CadLink (en segundo plano). Un dato nuevo lo cancela (no espera a
    /// que termine) y queda para la siguiente pausa. Lo guardado se vuelve a leer aqui mismo, fuera del hilo
    /// de la ventana, para las caches (Guardado). False si no se guardo.
    /// </summary>
    private async Task<bool> GuardarCalculoAsync(string ruta)
    {
        if (!_motores.TryGetValue(ruta, out var m) || !m.Libro.HayCambios)
        {
            _hojasPorGuardar.Remove(ruta);
            return true;
        }

        // Ya se esta guardando: ese guardado se encarga (si un dato lo cancela, el reloj lo vuelve a pedir).
        if (m.Guardando is not null)
        {
            return false;
        }

        HojaEstadoText.Text = "Guardando lo calculado en CadLink…";
        SoltarDelExcelEscondido(ruta);
        string? error = null;
        var guardado = false;
        var cancelado = false;
        LoGuardado? leido = null;
        var buscarSecciones = !_sinSeccionesDeLibro.Contains(ruta);
        using var cancelar = new CancellationTokenSource();
        m.Guardando = cancelar;
        _guardandoEnCadLink.Add(ruta);

        try
        {
            await Task.Run(() =>
            {
                m.Turno.Wait();

                try
                {
                    // Si llego un dato mientras se esperaba el turno, ya no se guarda ahora.
                    cancelar.Token.ThrowIfCancellationRequested();

                    if (m.Libro.HayCambios)
                    {
                        m.Libro.Guardar(ruta, null, cancelar.Token);
                        guardado = true;
                    }
                }
                catch (OperationCanceledException)
                {
                    cancelado = true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    error = ex.Message;
                }
                finally
                {
                    m.Turno.Release();
                }

                // Lo guardado, leido una vez y sin el turno (un dato nuevo no espera a esto).
                if (guardado)
                {
                    leido = LeerLoGuardado(ruta, buscarSecciones);
                }
            });
        }
        finally
        {
            m.Guardando = null;
            _guardandoEnCadLink.Remove(ruta);
        }

        if (cancelado)
        {
            // Sigue pendiente: lo vuelve a pedir el reloj tras la pausa que sigue al dato.
            _hojasPorGuardar.Add(ruta);
            return false;
        }

        return Guardado(ruta, m, error, leido);
    }

    /// <summary>
    /// Lo calculado en CadLink va al archivo ya (antes de que Excel tome el libro: macros,
    /// «Calcular aquí», exportar).
    /// </summary>
    private void GuardarCalculoAhora(string ruta)
    {
        if (!_motores.TryGetValue(ruta, out var m) || !m.Libro.HayCambios)
        {
            return;
        }

        // Una macro corriendo tiene el libro (y puede estar esperando un cuadro en esta ventana):
        // esperarla aqui trabaria CadLink. Ella guarda al terminar.
        if (_macroCorriendo)
        {
            HojaEstadoText.Text = "La macro sigue corriendo: el libro se guarda cuando termine.";
            return;
        }

        SoltarDelExcelEscondido(ruta);
        string? error = null;
        LoGuardado? leido = null;
        Cursor = System.Windows.Input.Cursors.Wait;

        // El que iba en segundo plano se deja (este guarda ya): asi no se espera a que termine.
        m.Guardando?.Cancel();
        m.Turno.Wait();

        try
        {
            // El de segundo plano pudo terminar mientras se esperaba el turno.
            if (m.Libro.HayCambios)
            {
                m.Libro.Guardar(ruta);
                leido = LeerLoGuardado(ruta, !_sinSeccionesDeLibro.Contains(ruta));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error = ex.Message;
        }
        finally
        {
            m.Turno.Release();
            Cursor = null;
        }

        Guardado(ruta, m, error, leido);
    }

    // ---------------------------------------------------------------- la hoja como app

    /// <summary>La hoja se ve como app (como MDOC Viento); si no, como la hoja de Excel (como sale en la memoria).</summary>
    private bool _modoApp = true;

    /// <summary>Lo que muestra la app ahora: con la misma estructura solo se cambian los valores.</summary>
    private string _appFirma = string.Empty;

    /// <summary>Libro, hoja y version del calculo de lo que ya se pinto: si no cambian, no se rehace nada.</summary>
    private string _appClave = string.Empty;

    private void OnHojaCambiarModo(object sender, RoutedEventArgs e)
    {
        if (_excelIntegrado is not null)
        {
            QuitarExcelIntegrado(recordar: false);
        }

        _modoApp = !_modoApp;
        HojaModoButton.Content = _modoApp ? "Ver como hoja" : "Ver como app";
        _appFirma = string.Empty;
        _appClave = string.Empty;
        _hojaFirma = string.Empty;
        _ = PintarHojaAsync();
    }

    /// <summary>Lo que ya tiene la pagina de la app: solo se le mandan los valores que cambian.</summary>
    private readonly Dictionary<string, string> _appValores = new();

    /// <summary>Libro y hoja que muestra la app: al volver a pintarla se queda donde estaba.</summary>
    private string _appMostrada = string.Empty;

    /// <summary>Los botones de macro de cada libro, leidos una vez por cada version del archivo.</summary>
    private readonly Dictionary<string, (DateTime Fecha, Dictionary<string, List<BotonMacro>> Botones)> _botonesApp = new(StringComparer.OrdinalIgnoreCase);

    private List<BotonMacro>? BotonesDeApp(string ruta, string hoja, DateTime fecha)
    {
        if (!_botonesApp.TryGetValue(ruta, out var b) || b.Fecha != fecha)
        {
            try
            {
                b = (fecha, BotonesMacro.Leer(ruta));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                b = (fecha, new Dictionary<string, List<BotonMacro>>());
            }

            _botonesApp[ruta] = b;
        }

        return b.Botones.TryGetValue(hoja, out var lista) ? lista : null;
    }

    /// <summary>
    /// Pinta la hoja como app: sus apartados, datos (cajas y listas), resultados, revisiones y
    /// botones de macro, calculados por CadLink. Si ya se esta viendo la misma app, solo se
    /// cambian los valores. False si este libro no se puede ver como app (CadLink no lo pudo
    /// leer): entonces se ve como hoja.
    /// </summary>
    private async Task<bool> PintarAppAsync(string ruta, string nombreHoja)
    {
        var motor = await MotorAsync(ruta);

        // El libro con su formato (de la cache casi siempre; si no, se lee fuera del hilo de la ventana).
        var libro = await Task.Run(() => _armadorHojas.Libro(ruta, out _));
        var hoja = libro?.Hoja(nombreHoja);

        if (motor is null || libro is null || hoja is null || motor.Libro.Hoja(hoja.Nombre) is null)
        {
            return false;
        }

        var fi = new FileInfo(ruta);

        // Con el libro abierto en el Excel del usuario calcula Excel (lo que escribe va ahi, en
        // vivo): la app muestra los valores de Excel. Si no, los calcula CadLink.
        IReadOnlyDictionary<(int Fila, int Columna), object?>? vivos = null;

        if (_hojaRuta is not null && !CalculaCadLink(ruta) && TablaDeHoja.RangoDeVista(libro, hoja) is { } rango)
        {
            var leidos = ExcelEnVivo.Leer(new[] { new PedidoEnVivo(ruta, hoja.Nombre, rango) }, out _, out _);
            leidos.TryGetValue(ArmadorMemoria.ClaveVivo(ruta, hoja.Nombre, rango), out vivos);
        }

        var clave = $"{ruta}|{nombreHoja}|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(motor.Libro)}|{motor.Libro.Version}|" +
                    $"{fi.LastWriteTimeUtc.Ticks}|{Tema.Oscuro}|" +
                    (vivos is null ? string.Empty : Firma(new Dictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>> { ["v"] = vivos }));

        if (clave == _appClave)
        {
            return true;
        }

        var botones = BotonesDeApp(ruta, hoja.Nombre, fi.LastWriteTimeUtc);
        AppDeHoja app;
        string firmaDeLaApp;

        try
        {
            (app, firmaDeLaApp) = await Task.Run(() =>
            {
                motor.Turno.Wait();

                try
                {
                    var armada = AppDeHoja.Armar(motor.Libro, libro, hoja.Nombre, Path.GetFileName(ruta), botones, vivos);
                    return (armada, armada.Firma);
                }
                finally
                {
                    motor.Turno.Release();
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            HojaEstadoText.Text = ex.Message;
            return true;
        }

        if (!await AsegurarVistaHojaAsync() || _vistaHoja?.CoreWebView2 is not { } core)
        {
            return true;
        }

        _appClave = clave;
        var firma = ruta + "|" + firmaDeLaApp + "|" + Tema.Oscuro;

        if (firma == _appFirma)
        {
            // La misma app: solo los valores que cambiaron (no se pierde lo que se escribe ni el lugar).
            try
            {
                var nuevos = GeneradorApp.Valores(app, _appValores);

                if (nuevos != "{}")
                {
                    await core.ExecuteScriptAsync("window.cadlink && cadlink(" + nuevos + ")");
                }
            }
            catch (InvalidOperationException)
            {
                _appFirma = string.Empty;
            }

            return true;
        }

        // Otra app (u otra hoja): se escribe la pagina. Si es la misma hoja, se queda donde estaba.
        var mostrada = ruta + "|" + hoja.Nombre;

        if (mostrada == _appMostrada)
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
        }
        else
        {
            _hojaScroll = "0,0";
        }

        _appMostrada = mostrada;
        _appFirma = firma;
        _appValores.Clear();
        GeneradorApp.Valores(app, _appValores);
        var titulo = _hojaEntrada?.Titulo ?? Path.GetFileNameWithoutExtension(ruta);

        // Las visibles, y la que se muestra aunque esté oculta (las conexiones del libro de acero
        // lo están y se abren desde el panel de la pestaña): así la lista dice dónde se está.
        // Ronda 26: sin las que CadLink no muestra (DATOS y MASA PARTICIPATIVA del libro de sismo; en Excel siguen).
        var hojas = libro.Hojas.Where(h => (!h.Oculta && !CadLink.Memorias.Proyecto.CatalogoMemoria.OcultaEnCadLink(_hojaEntrada, h.Nombre)) || h.Nombre == hoja.Nombre).Select(h => h.Nombre).ToList();
        var aviso = motor.Libro.CalculaTodo
            ? null
            : "CadLink todavía no calcula todo este libro (" + LoQueNoCalcula(motor.Libro) + "): esas celdas se quedan con el valor de Excel.";
        var destino = Path.Combine(Path.GetDirectoryName(RutaVista())!, "app.html");

        // La pagina se escribe fuera del hilo de la ventana; lo de las macros (MotivoSinCadLink usa lo de la
        // ventana) se pregunta antes, aqui.
        var oscuro = Tema.Oscuro;
        var motivos = app.Botones.Select(b => b.Macro).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x, x => MotivoSinCadLink(ruta, x), StringComparer.OrdinalIgnoreCase);
        var entrada = _hojaEntrada;
        var html = await Task.Run(() => GeneradorApp.Html(app, titulo, hojas, oscuro, aviso, x => motivos.TryGetValue(x, out var mo) ? mo : "no se revisó", entrada));
        await File.WriteAllTextAsync(destino, html, new System.Text.UTF8Encoding(false));
        core.Navigate(new Uri(destino).AbsoluteUri + "?v=" + (++_vueltaVista).ToString(System.Globalization.CultureInfo.InvariantCulture));
        HojaEstadoText.Text = vivos is not null
            ? $"● En vivo con Excel: {Path.GetFileName(ruta)} · «{hoja.Nombre}» (el libro está abierto en tu Excel: ahí se calcula)."
            : $"{titulo} · «{hoja.Nombre}»: {app.Datos} datos y {app.Resultados} resultados. Escribe los datos y CadLink calcula al momento, sin Excel.";
        return true;
    }

    /// <summary>Guarda lo calculado en CadLink y pone Excel en la pestaña.</summary>
    private bool GuardarYMostrarExcel(string ruta)
    {
        GuardarCalculoAhora(ruta);
        return MostrarExcelIntegrado();
    }

    /// <summary>
    /// Despues de guardar lo calculado en CadLink. «leido»: lo guardado ya leido en segundo plano
    /// (LeerLoGuardado): lo toman la cache de la pestaña, la de la memoria y las secciones del libro, y nada
    /// se vuelve a leer en este hilo. Sin el (o si el archivo ya cambio), como antes: se olvida y se lee
    /// cuando se pida.
    /// </summary>
    private bool Guardado(string ruta, MotorDeLibro m, string? error, LoGuardado? leido = null)
    {
        if (error is not null)
        {
            // Lo tiene abierto otro programa (Excel del usuario): se reintenta en unos segundos.
            HojaEstadoText.Text = "No se pudo guardar lo calculado (¿el libro está abierto en Excel?): " + error;
            _hojasPorGuardar.Add(ruta);
            _timerGuardarHoja?.Stop();
            _timerGuardarHoja?.Start();
            return false;
        }

        var fi = new FileInfo(ruta);
        m.Fecha = fi.LastWriteTimeUtc;
        m.Tamano = fi.Length;
        _hojasPorGuardar.Remove(ruta);
        _guardadoPorCadLink[ruta] = (fi.LastWriteTimeUtc, fi.Length);

        if (leido is not null && _armadorHojas.Recordar(ruta, leido.Libro, leido.Fecha, leido.Tamano))
        {
            if (_armador is not null && !_armador.Recordar(ruta, leido.Libro, leido.Fecha, leido.Tamano))
            {
                _armador.Olvidar(ruta);
            }

            if (leido.Secciones is { } secciones)
            {
                if (!leido.ConTabla)
                {
                    _sinSeccionesDeLibro.Add(ruta);
                }

                PasarSeccionesDeLibro(ruta, secciones);
            }
        }
        else
        {
            _armador?.Olvidar(ruta);
            _armadorHojas.Olvidar(ruta);
            SincronizarSeccionesDeLibro(ruta);
        }

        // Guardar no cambia los dibujos: los botones leidos siguen siendo los del archivo.
        if (_botonesApp.TryGetValue(ruta, out var b))
        {
            _botonesApp[ruta] = (fi.LastWriteTimeUtc, b.Botones);
        }

        // Ni las macros (EscritorLibro copia xl/vbaProject.bin tal cual): no se vuelve a abrir el archivo para sacar su huella en
        // este hilo, como pasaba al pintar la hoja despues de cada macro.
        if (_macrosDeLibros.TryGetValue(ruta, out var mc) && mc is not null)
        {
            mc.Fecha = fi.LastWriteTimeUtc;
        }

        HojaEstadoText.Text = $"Guardado {DateTime.Now:HH:mm:ss}: {Path.GetFileName(ruta)} · calculado en CadLink" +
                              (_memoria is null ? string.Empty : " · la memoria ya tiene los cambios.");
        _hojaFirma = string.Empty;
        ProgramarVistaSiSeVe();
        return true;
    }
}
