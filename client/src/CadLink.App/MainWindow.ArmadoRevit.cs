using System.IO;
using System.Windows;
using CadLink.App.Models;
using CadLink.Cad;
using CadLink.Revit.Nucleo;
using Microsoft.Win32;

namespace CadLink.App;

/// <summary>
/// El <b>armado</b> que viaja al complemento de Revit, dentro del mismo
/// <c>.cadlink-modelo.json</c>.
/// </summary>
/// <remarks>
/// <para>
/// Sale de la tabla de secciones de concreto con <b>las mismas funciones</b> que dibujan en
/// AutoCAD y en la vista previa: las posiciones de las varillas, la cama de los bastones, los
/// estribos por zonas y los tramos de los bastones. Revit no vuelve a decidir nada; solo
/// coloca. Si cambia una regla aqui, cambia en los tres sitios a la vez.
/// </para>
/// <para>
/// Fase 1: trabes, contratrabes, columnas y dados <b>rectangulares</b>, con corridas,
/// laterales, bastones y estribos. Sin grapas, diamante ni zuncho.
/// </para>
/// </remarks>
public partial class MainWindow
{
    /// <summary>
    /// Pone el armado en el modelo que va a Revit. Devuelve cuantas barras quedaron armadas.
    /// </summary>
    private int AgregarArmado(ModeloJson m)
    {
        var armados = new List<ArmadoJson>();
        var filas = new Dictionary<string, SeccionConcretoRow>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in _datos.SeccionesConcreto)
        {
            var tipo = TipoParaRevit(s.Elemento, s.Id);
            var id = (s.Id ?? string.Empty).Trim();

            if (tipo is null || s.EsCircular || id.Length == 0 || filas.ContainsKey(id))
            {
                continue;
            }

            armados.Add(ArmadoConReceta(s, tipo.Value));
            filas[id] = s;
        }

        if (armados.Count == 0)
        {
            return 0;
        }

        var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sinFila = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var armadas = 0;

        foreach (var b in m.Barras)
        {
            if (b.Clase is not (ClasePieza.Trabe or ClasePieza.Columna)
                || b.Seccion.Forma != FormaSeccion.Rectangulo)
            {
                continue;
            }

            var hallado = EmparejarArmado.Buscar(
                b.Seccion.Nombre, b.Clase, b.Seccion.AnchoM, b.Seccion.PeralteM, armados);

            if (hallado.Armado is null)
            {
                // Una vez por seccion, no por barra: trescientas trabes iguales son UN aviso.
                if (sinFila.Add(b.Seccion.Nombre))
                {
                    m.Avisos.Add($"«armado sin fila»: {b.Seccion.Nombre}: {hallado.Motivo}");
                }

                continue;
            }

            var fila = filas[hallado.Armado.Id];
            var largo = Distancia(b.P1, b.P2);

            if (largo <= 0)
            {
                continue;
            }

            b.Armado = ArmadoDeBarra(fila, hallado.Armado, largo, hallado.Por);
            usados.Add(hallado.Armado.Id);
            armadas++;
        }

        m.Armados = armados.Where(a => usados.Contains(a.Id)).ToList();
        return armadas;
    }

    /// <summary>Lo que no depende de la longitud: la seccion y sus varillas.</summary>
    private static ArmadoJson ArmadoDe(SeccionConcretoRow s, TipoElemento tipo)
    {
        var rec = RecubrimientoDe(s);
        Varilla.TryDiametroCm(s.Estribo, out var de);

        var a = new ArmadoJson
        {
            Id = s.Id.Trim(),
            Tipo = tipo.ToString(),
            BaseCm = s.BaseCm,
            AlturaCm = s.AlturaCm,
            RecubrimientoCm = rec,
            ClaveEstribo = Varilla.Normalizar(s.Estribo),
            DiamEstriboCm = de
        };

        // LAS MISMAS POSICIONES que la vista previa y las grapas: TodasLasVarillas.
        foreach (var (refV, x, y, r) in TodasLasVarillas(s, de, rec))
        {
            var (clave, lecho) = refV.Lecho switch
            {
                LechoVarilla.EsquinaSuperior => (s.DiamEsqSup, "Superior"),
                LechoVarilla.IntermediaSuperior => (s.DiamIntSupEfectivo, "Superior"),
                LechoVarilla.EsquinaInferior => (s.DiamEsqInfEfectivo, "Inferior"),
                LechoVarilla.IntermediaInferior => (s.DiamIntInfEfectivo, "Inferior"),
                _ => (s.DiamInter, "Lateral")
            };

            a.Varillas.Add(new VarillaJson
            {
                Clave = Varilla.Normalizar(clave),
                DiamCm = r * 2,
                XCm = x,
                YCm = y,
                Lecho = lecho
            });
        }

        return a;
    }

    /// <summary>
    /// Como se arma la seccion en Revit. Es <see cref="TipoDe"/> mas los elementos que en AutoCAD no
    /// llevan alzado pero en Revit SI se arman: el CASTILLO como columna (vertical) y las CADENAS y el
    /// CABEZAL como trabe (horizontal).
    /// </summary>
    /// <remarks>
    /// Sin esto los castillos no iban en el .cadlink-armado.json, y en «Armar por tipo» los tipos
    /// «K 15X15» salian sin ninguna seccion que elegir: no se podian marcar.
    /// </remarks>
    private static TipoElemento? TipoParaRevit(string? elemento, string? id)
    {
        if (TipoDe(elemento, id) is { } t)
        {
            return t;
        }

        var e = (elemento ?? string.Empty).Trim().ToUpperInvariant();
        var i = (id ?? string.Empty).Trim().ToUpperInvariant();

        if (e.StartsWith("CASTILLO", StringComparison.Ordinal) || i.StartsWith("K-", StringComparison.Ordinal))
        {
            return TipoElemento.Columna;
        }

        if (e.StartsWith("CADENA", StringComparison.Ordinal) || e == SeccionConcretoRow.ElementoCabezal
            || i.StartsWith("CC-", StringComparison.Ordinal) || i.StartsWith("CD-", StringComparison.Ordinal)
            || i.StartsWith("CI-", StringComparison.Ordinal))
        {
            return TipoElemento.Trabe;
        }

        return null;
    }

    /// <summary>Lo que si depende de la longitud: estribos y bastones de UNA barra.</summary>
    private ArmadoBarraJson ArmadoDeBarra(
        SeccionConcretoRow s, ArmadoJson a, double largoM, string por)
    {
        var rec = RecubrimientoDe(s);
        Varilla.TryDiametroCm(s.Estribo, out var de);

        var sep = Separaciones(s.SeparacionCm);
        var tipo = TipoParaRevit(s.Elemento, s.Id);

        // LOS MISMOS ESTRIBOS QUE EL ALZADO: CentrosDeAlzado, con la longitud de ESTA pieza.
        var centros = Estribos.CentrosDeAlzado(
            largoM, sep[0] / 100, sep[1] / 100, sep[2] / 100,
            vertical: !a.EsHorizontal,
            esColumna: tipo == TipoElemento.Columna);

        var bastones = LlevaBastones(s) ? BastonesCad(s) : new List<BastonCad>();

        if (a.EsHorizontal && bastones.Any(CadLink.Cad.Bastones.EsValido))
        {
            CadLink.Cad.Bastones.QuitarEstribosExtremos(centros);
        }

        var ab = new ArmadoBarraJson
        {
            Id = a.Id,
            Por = por,
            LargoM = largoM,
            EstribosM = centros
        };

        // Y LOS MISMOS BASTONES: su cama pegada al lecho, como en el corte, y sus tramos con la
        // longitud real, como en el alzado.
        var margen = MargenBastonesM(s);

        foreach (var bas in bastones)
        {
            var cama = CamaDeBaston(s, bas, de, rec);

            if (cama is null)
            {
                continue;
            }

            foreach (var t in CadLink.Cad.Bastones.Tramos(bas, largoM, margen))
            {
                ab.Bastones.Add(new TramoBastonJson
                {
                    Clave = bas.Var.Clave,
                    DiamCm = bas.Var.Cm,
                    Lecho = bas.Posicion == PosicionBaston.Superior ? "Superior" : "Inferior",
                    XsCm = cama.Value.Xs,
                    YCm = cama.Value.Y,
                    IniM = t.Ini,
                    FinM = t.Fin,
                    GanchoIni = t.GanchoIzq,
                    GanchoFin = t.GanchoDer
                });
            }
        }

        return ab;
    }

    /// <summary>
    /// La fila con su RECETA: las reglas de estribos y bastones para armarla en una pieza de
    /// cualquier longitud. Es lo que usa «Armar por tipo» en Revit, donde la longitud la pone la
    /// pieza dibujada en Revit y no el modelo de ETABS.
    /// </summary>
    private ArmadoJson ArmadoConReceta(SeccionConcretoRow s, TipoElemento tipo)
    {
        var a = ArmadoDe(s, tipo);
        var rec = RecubrimientoDe(s);
        Varilla.TryDiametroCm(s.Estribo, out var de);

        a.SeparacionesCm = Separaciones(s.SeparacionCm).Take(3).ToList();

        // El rotulo, con la MISMA funcion que el plano de AutoCAD: de ahi salen las propiedades
        // de tipo que lee la etiqueta en Revit.
        a.Rotulo = SeccionDrawer.LineasDeRotulo(AFormatoCad(s));
        a.Elemento = a.Rotulo.Count > 0 ? a.Rotulo[0] : string.Empty;

        var bastones = LlevaBastones(s)
            ? BastonesCad(s).Where(CadLink.Cad.Bastones.EsValido).ToList()
            : new List<BastonCad>();

        // ---- El DIAMANTE y las GRAPAS, como los dibuja AutoCAD: a Revit como estribos de verdad ----
        //
        // El diamante abraza las MISMAS varillas que el corte (CentrosDelDiamante): cada vertice es
        // el centro de su varilla corrido hacia fuera su radio y medio diametro del diamante, para
        // que el alambre pase por fuera de ella. La grapa va de varilla a varilla, corrida igual.
        var deEst = de;
        var dDia = DiametroDelDiamante(s, deEst);

        if (s.LlevaDiamante && dDia > 0 && CentrosDelDiamante(s, deEst, rec, dDia) is { Count: >= 3 } centros)
        {
            var cx = s.BaseCm / 2;
            var cy = s.AlturaCm / 2;
            var ex = new EstriboExtraJson
            {
                Que = "diamante",
                Clave = Varilla.Normalizar(string.IsNullOrWhiteSpace(s.DiamEstriboDiamante) ? s.Estribo : s.DiamEstriboDiamante),
                DiamCm = dDia,
                Cerrado = true
            };

            foreach (var (x, y, r) in centros)
            {
                var (ux, uy) = (x - cx, y - cy);
                var l = Math.Sqrt((ux * ux) + (uy * uy));
                var k = l < 1e-6 ? 0 : (r + (dDia / 2)) / l;
                ex.XsCm.Add(x + (ux * k));
                ex.YsCm.Add(y + (uy * k));
            }

            a.Extras.Add(ex);
        }

        var todas = TodasLasVarillas(s, deEst, rec);

        foreach (var g in s.Grapas)
        {
            var va = todas.FirstOrDefault(t => t.Ref.Equals(g.A));
            var vb = todas.FirstOrDefault(t => t.Ref.Equals(g.B));

            if (va.R <= 0 || vb.R <= 0)
            {
                continue;
            }

            var dG = Varilla.TryDiametroCm(g.Diametro, out var dg) && dg > 0 ? dg : deEst;
            var (ux, uy) = (vb.X - va.X, vb.Y - va.Y);
            var l = Math.Sqrt((ux * ux) + (uy * uy));

            if (l < 1)
            {
                continue;
            }

            (ux, uy) = (ux / l, uy / l);
            var ea = va.R + (dG / 2);
            var eb = vb.R + (dG / 2);

            a.Extras.Add(new EstriboExtraJson
            {
                Que = "grapa",
                Clave = Varilla.Normalizar(g.Diametro),
                DiamCm = dG,
                XsCm = new List<double> { va.X - (ux * ea), vb.X + (ux * eb) },
                YsCm = new List<double> { va.Y - (uy * ea), vb.Y + (uy * eb) }
            });
        }

        a.QuitarEstribosExtremos = a.EsHorizontal && bastones.Count > 0;
        a.MargenBastonesM = MargenBastonesM(s);

        foreach (var bas in bastones)
        {
            var cama = CamaDeBaston(s, bas, de, rec);

            if (cama is null)
            {
                continue;
            }

            a.Bastones.Add(new BastonRecetaJson
            {
                Clave = bas.Var.Clave,
                DiamCm = bas.Var.Cm,
                Lecho = bas.Posicion == PosicionBaston.Superior ? "Superior" : "Inferior",
                XsCm = cama.Value.Xs,
                YCm = cama.Value.Y,
                Ubicacion = bas.Ubicacion.ToString(),
                DistanciaM = bas.DistanciaM
            });
        }

        return a;
    }

    /// <summary>
    /// El boton «Armado para Revit»: escribe TODAS las secciones de la tabla en un
    /// <c>.cadlink-armado.json</c>, para el boton «Armar por tipo» del complemento de Revit.
    /// </summary>
    /// <remarks>
    /// No hace falta el modelo de ETABS: en Revit se asigna una seccion a cada TIPO de columna o
    /// trabe del proyecto y se arman todas sus piezas de un jalon.
    /// </remarks>
    private void OnArmadoParaRevit(object sender, RoutedEventArgs e)
    {
        CerrarEdicionDeLasHojas();

        var armados = ArmadosParaRevit(out var saltadas, out var bastonesFuera);

        if (armados.Count == 0)
        {
            MessageBox.Show(this,
                "No hay secciones que mandar: el armado para Revit lleva las trabes, contratrabes, cadenas, "
                + "columnas, castillos y dados RECTANGULARES de la hoja de secciones de concreto.",
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var nombre = string.IsNullOrWhiteSpace(_archivoActual)
            ? "secciones"
            : Path.GetFileNameWithoutExtension(_archivoActual);

        var dialogo = new SaveFileDialog
        {
            Title = "Guardar las secciones para armarlas en Revit",
            Filter = ArchivoArmado.Filtro,
            DefaultExt = ArchivoArmado.Extension,
            FileName = nombre + ArchivoArmado.Extension
        };

        if (dialogo.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            ArchivoArmado.Guardar(new ArchivoArmadoJson
            {
                Aplicacion = AppInfo.ProductName + " " + AppInfo.Version,
                Fecha = DateTime.Now,
                Origen = _archivoActual,
                Armados = armados
            }, dialogo.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "No se pudo guardar el archivo:\n\n" + ex.Message,
                AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        StatusText.Text = $"{armados.Count} seccion(es) listas para armar en Revit: {Path.GetFileName(dialogo.FileName)}";

        MessageBox.Show(this,
            $"Se guardaron {armados.Count} seccion(es): {string.Join(", ", armados.Select(a => a.Id).Take(30))}"
            + (armados.Count > 30 ? "…" : string.Empty) + ".\n\n"
            + "En Revit: pestaña CadLink → «Armar por tipo», abre este archivo, elige la seccion de "
            + "cada tipo de columna y de trabe, y pulsa Armar. Se arman todas las piezas de cada "
            + "tipo de un jalon."
            + $"\n\nBastones: {armados.Sum(a => a.Bastones.Count)} en {armados.Count(a => a.Bastones.Count > 0)} seccion(es)."
            + (bastonesFuera.Count == 0 ? string.Empty
                : "\nNo van todos los bastones de: " + string.Join("; ", bastonesFuera.Take(10))
                  + (bastonesFuera.Count > 10 ? "…" : string.Empty))
            + (saltadas.Count == 0 ? string.Empty
                : "\n\nNo van (circulares, sin ID de elemento conocido o repetidas; las formas especiales en L o T tampoco): " + string.Join(", ", saltadas.Take(12))
                  + (saltadas.Count > 12 ? "…" : string.Empty)),
            AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>
    /// Todas las secciones de la tabla como van a Revit, con su receta. Lo usan «Armado para Revit» y
    /// el enlace en vivo.
    /// </summary>
    private List<ArmadoJson> ArmadosParaRevit(out List<string> saltadas, out List<string> bastonesFuera)
    {
        var armados = new List<ArmadoJson>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        saltadas = new List<string>();
        bastonesFuera = new List<string>();

        foreach (var s in _datos.SeccionesConcreto)
        {
            var tipo = TipoParaRevit(s.Elemento, s.Id);
            var id = (s.Id ?? string.Empty).Trim();

            if (id.Length == 0)
            {
                continue;
            }

            if (tipo is null || s.EsCircular)
            {
                saltadas.Add(id);
                continue;
            }

            if (!ids.Add(id))
            {
                saltadas.Add(id + " (repetido)");
                continue;
            }

            var a = ArmadoConReceta(s, tipo.Value);
            armados.Add(a);

            // LOS BASTONES QUE NO VAN, y por que: antes se quedaban fuera sin decir nada.
            if (s.Bastones.Count > a.Bastones.Count)
            {
                bastonesFuera.Add(!LlevaBastones(s)
                    ? $"{id} (solo trabes y contratrabes llevan bastones)"
                    : $"{id} ({a.Bastones.Count} de {s.Bastones.Count}: sin diametro o largo, repetido en su lecho, o no cabe dentro del estribo)");
            }
        }

        return armados;
    }

    /// <summary>
    /// EL ENLACE EN VIVO: al guardar, todas las secciones van al archivo que vigila el complemento de
    /// Revit. Si el enlace esta apagado en Revit no pasa nada; si falla, no estorba al guardar.
    /// </summary>
    private void EnviarAlEnlaceEnVivo()
    {
        try
        {
            CerrarEdicionDeLasHojas();
            var armados = ArmadosParaRevit(out _, out _);

            if (armados.Count == 0)
            {
                return;
            }

            EnlaceEnVivo.Escribir(new ArchivoArmadoJson
            {
                Aplicacion = AppInfo.ProductName + " " + AppInfo.Version,
                Fecha = DateTime.Now,
                Origen = _archivoActual ?? string.Empty,
                Armados = armados
            });
        }
        catch (Exception)
        {
            // Es una comodidad: guardar el trabajo ya salio bien.
        }
    }

    private static double RecubrimientoDe(SeccionConcretoRow s) =>
        s.RecubrimientoCm > 0 ? s.RecubrimientoCm : 2.5;

    private static double Distancia(PuntoJson a, PuntoJson b) =>
        Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2) + Math.Pow(b.Z - a.Z, 2));
}
