using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  1.3 ANÁLISIS DE CARGAS CON EL LIBRO DE LAS NTC 2023 (RONDA 27; ver CargasEnLaMemoria.cs)
//
//  Si la seccion trae el libro de cargas de las NTC 2023 (su nombre CARGAS_NTC2023), sus hojas DATOS, LOSAS, MUROS,
//  EQUIPOS y RESUMEN no se copian: CadLink pone, en el orden de las hojas elegidas, por cada sistema que el proyecto
//  tiene su subtitulo, el corte de sus capas (figura numerada del capitulo) y su tabla; despues los equipos y el
//  resumen. Las demas hojas del libro (MATERIALES) salen como siempre. Los valores son los del libro calculado por
//  CadLink, con lo que Excel tenga en pantalla si esta abierto (como los dibujos de las hojas).
// ============================================================================

public sealed partial class ArmadorMemoria
{
    /// <summary>
    /// La seccion con el libro de cargas de las NTC 2023: true si la armo (con lo que pudo); false si el libro no es ese y va como
    /// siempre (AgregarCalculos).
    /// </summary>
    private bool AgregarCargasNtc(MemoriaArmada doc, SeccionMemoria s, FuenteExcel f, string numero, string titulo,
        IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos, Func<string> siguienteFigura)
    {
        if (string.IsNullOrWhiteSpace(f.Archivo))
        {
            return false;
        }

        var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);

        if (Libro(ruta, out _) is not { } libro || !CargasNtc2023.EsLibro(libro))
        {
            return false;
        }

        string firma;

        try
        {
            var fi = new FileInfo(ruta);
            firma = fi.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|"
                    + fi.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Huella(DatosEnVivo(ruta, vivos));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Avisar(doc, $"{numero} {titulo}: no se pudo leer «{Path.GetFileName(ruta)}» ({ex.Message}).");
            return true;
        }

        if (CalculoConVivos(ruta, vivos, firma, out var error) is not { } calc || CargasNtc2023.Leer(calc) is not { } cargas)
        {
            Avisar(doc, $"{numero} {titulo}: no se pudo calcular «{Path.GetFileName(ruta)}» ({error}).");
            return true;
        }

        var archivo = Path.GetFileName(ruta);
        var otras = new List<HojaIncluida>();
        var primera = true;
        var sistemas = 0;

        void Subtitulo(string texto, bool hojaNueva = false)
        {
            doc.Cuerpo.Add(new BloqueParrafo(texto, hojaNueva ? TipoParrafo.SubtituloEnHojaNueva : TipoParrafo.Subtitulo));
        }

        void Tabla(TablaMemoria t)
        {
            doc.Cuerpo.Add(new BloqueTabla(t, archivo, false));
            primera = false;
        }

        void Sistema(SistemaDelLibroDeCargas sis)
        {
            // Un sistema por hoja: su subtitulo, su corte con el pie y su tabla juntos (sin subtitulos sueltos al pie de la hoja
            // ni el corte en una hoja y su tabla en la siguiente).
            Subtitulo(CargasEnLaMemoria.Subtitulo(sis), sistemas++ > 0);
            var tabla = sis.Tipo == TipoDeSistema.Muro ? CargasEnLaMemoria.DeMuro(sis) : CargasEnLaMemoria.DeLosa(sis);

            // El corte de las capas, como figura numerada (con la casilla de los dibujos de CadLink), del alto en que caben dos por
            // hoja (DosPorHoja) y, si su tabla es larga, del que deja la tabla en la misma hoja (CargasEnLaMemoria.AltoDelCorte).
            if (f.Diagramas)
            {
                var pie = CargasEnLaMemoria.Pie(sis);
                var figura = new FiguraDeCadLink(pie, new[] { CargasNtc2023.Dibujo(sis, compacto: true) }, "cargas|compacto|" + sis.Huella)
                {
                    DosPorHoja = true,
                    AltoMaximoPt = CargasEnLaMemoria.AltoDelCorte(pie, tabla.Filas.Count),
                };
                var bloque = new BloqueDibujo(figura, siguienteFigura(), figura.Pie, archivo, sis.Hoja);
                doc.Cuerpo.Add(bloque);
                doc.Figuras.Add(bloque);
            }

            Tabla(tabla);
        }

        foreach (var h in f.Hojas.Where(x => Cumple(libro, x.SoloSi)))
        {
            var hoja = h.Nombre.Trim();

            if (!CargasEnLaMemoria.LaPintaCadLink(hoja))
            {
                otras.Add(h);
                continue;
            }

            if (hoja.Equals(CargasNtc2023.HojaDatos, StringComparison.OrdinalIgnoreCase))
            {
                Subtitulo("Datos del proyecto");
                Tabla(CargasEnLaMemoria.DeDatos(cargas));
            }
            else if (hoja.Equals(CargasNtc2023.HojaLosas, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var sis in cargas.Losas.Where(x => x.EnLaMemoria))
                {
                    Sistema(sis);
                }
            }
            else if (hoja.Equals(CargasNtc2023.HojaMuros, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var sis in cargas.Muros.Where(x => x.EnLaMemoria))
                {
                    Sistema(sis);
                }
            }
            else if (hoja.Equals(CargasNtc2023.HojaEquipos, StringComparison.OrdinalIgnoreCase))
            {
                if (CargasEnLaMemoria.DeEquipos(cargas) is { } t)
                {
                    Subtitulo("Tinacos y equipos", sistemas++ > 0);
                    Tabla(t);
                }
            }
            else
            {
                // RESUMEN: los sistemas de piso y los muros que salen en la memoria.
                var losas = CargasEnLaMemoria.ResumenDeLosas(cargas);
                var muros = CargasEnLaMemoria.ResumenDeMuros(cargas);

                if (losas is null && muros is null)
                {
                    continue;
                }

                Subtitulo("RESUMEN");

                if (losas is not null)
                {
                    doc.Cuerpo.Add(new BloqueParrafo("Cargas de los sistemas de piso, kg/m² (las que van a ETABS y al diseño de las losas):", TipoParrafo.Normal));
                    Tabla(losas);
                }

                if (muros is not null)
                {
                    doc.Cuerpo.Add(new BloqueParrafo("Cargas de los muros:", TipoParrafo.Normal));
                    Tabla(muros);
                }
            }
        }

        // Lo demas del libro (MATERIALES), como siempre.
        if (otras.Count > 0)
        {
            var resto = new FuenteExcel
            {
                Archivo = f.Archivo,
                Hojas = otras,
                ComoImagen = f.ComoImagen,
                HojaPorPagina = f.HojaPorPagina && !primera,
                Diagramas = f.Diagramas,
                UsarDatosDeEjemplo = f.UsarDatosDeEjemplo,
            };
            AgregarCalculos(doc, s, resto, numero, titulo, vivos, siguienteFigura);
        }

        return true;
    }
}
