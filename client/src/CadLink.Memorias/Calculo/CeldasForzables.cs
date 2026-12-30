using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS FORMULAS QUE EL LIBRO PRESENTA COMO DATO (SE PUEDEN FORZAR A MANO)
//
//  Algunos libros traen datos con una formula por omision: la cantidad de bastones de la hoja
//  TRABE («Cantidad = fórmula de bastones requeridos; escriba un número para forzarla»), «Colocar»
//  de la piel, o las fuerzas de la placa gusset que vienen de la hoja CONTRAVENTEO (PORTADA de
//  Conexiones de Acero: «Algunas celdas verdes traen una fórmula por omisión… Puede sobrescribirlas
//  con un valor»). En Excel se escribe encima y la formula se pierde; en CadLink se escribe encima
//  igual (el valor reemplaza la formula y se recalcula lo que depende), pero la formula del libro se
//  guarda para volver a «automático» (LibroCalculo.Forzar / Automatico).
//
//  La regla, la misma para todos los libros (sin nada escrito para uno en particular), sale de como
//  el libro le dice al ingeniero que celda escribe: una formula es forzable si tiene el COLOR DE LOS
//  DATOS de su hoja (el relleno de casi todas las celdas sin formula que usan las formulas: el verde
//  de Conexiones de Acero, el amarillo de TRABES). Ningun libro de la empresa usa la proteccion de
//  hojas ni celdas desbloqueadas (se reviso: 0 de 21), asi que eso no distingue nada; y las notas que
//  dicen «escriba para forzar» solo confirman lo que ya dice el color (ver forzar9.md). Los
//  resultados (sin el color de los datos) no se vuelven editables.
// ============================================================================

/// <summary>Las formulas de una hoja que el libro presenta como dato.</summary>
public static class CeldasForzables
{
    /// <summary>
    /// El color de los datos de la hoja («celdas verdes = datos», dice la losa): el relleno de casi
    /// todas las celdas sin formula que usan las formulas (al menos 3 y el 60 %; el blanco no cuenta).
    /// Null si la hoja no tiene uno claro.
    /// </summary>
    public static string? ColorDeDatos(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IEnumerable<int> filas, IReadOnlyList<int> columnas) => Colores(calc, formato, hf, filas, columnas).Datos;

    /// <summary>
    /// El color de los datos y, si con el se puede forzar, el mismo otra vez («Forzar»; null si no). Se puede
    /// forzar si en la hoja las formulas con el color de los datos son pocas junto a los datos de ese color (a lo
    /// mas la mitad): asi es en los libros que traen formulas por omision en sus datos (TRABE: 4 junto a 62 datos;
    /// Conexiones de Acero: de 1 a 4 junto a 20 a 46). En CS-PB de Rev. Muros el gris de sus 3 listas es tambien
    /// el de 342 resultados de la tabla: ahi el color no dice «dato» de una formula.
    /// </summary>
    public static (string? Datos, string? Forzar) Colores(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf,
        IEnumerable<int> filas, IReadOnlyList<int> columnas)
    {
        var colores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var conFormula = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var conReferencia = 0;

        foreach (var f in filas)
        {
            foreach (var c in columnas)
            {
                var clase = calc.Clase(hf.Nombre, f, c);

                if (clase is ClaseDeCelda.Resultado or ClaseDeCelda.Constante)
                {
                    if (formato.Estilos.Estilo(hf.EstiloEn(f, c)).Relleno is { } rf)
                    {
                        conFormula[rf] = conFormula.GetValueOrDefault(rf) + 1;
                    }

                    continue;
                }

                if (clase != ClaseDeCelda.Valor || !calc.EsDato(hf.Nombre, f, c))
                {
                    continue;
                }

                conReferencia++;

                if (formato.Estilos.Estilo(hf.EstiloEn(f, c)).Relleno is { } r)
                {
                    colores[r] = colores.GetValueOrDefault(r) + 1;
                }
            }
        }

        if (colores.Count == 0)
        {
            return (null, null);
        }

        var (color, veces) = colores.MaxBy(kv => kv.Value);

        if (veces < 3 || veces < 0.6 * conReferencia || color.Equals("FFFFFF", StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        return (color, conFormula.GetValueOrDefault(color) <= veces / 2.0 ? color : null);
    }

    /// <summary>
    /// Una celda con formula del libro (o ya forzada) que tiene el color de los datos: se escribe a mano
    /// encima. Las formulas de puro texto («="t·m"») no: son rotulos.
    /// </summary>
    /// <remarks>«colorParaForzar»: el de Colores(...).Forzar. Una celda ya forzada lo es siempre.</remarks>
    public static bool Es(LibroCalculo calc, LibroConFormato formato, HojaConFormato hf, string? colorParaForzar, int fila, int columna)
    {
        if (calc.Forzada(hf.Nombre, fila, columna) is not null)
        {
            return true;
        }

        if (colorParaForzar is null)
        {
            return false;
        }

        var clase = calc.Clase(hf.Nombre, fila, columna);

        if (clase is not (ClaseDeCelda.Resultado or ClaseDeCelda.Constante))
        {
            return false;
        }

        return string.Equals(formato.Estilos.Estilo(hf.EstiloEn(fila, columna)).Relleno, colorParaForzar, StringComparison.OrdinalIgnoreCase)
               && !(clase == ClaseDeCelda.Constante && calc.Valor(hf.Nombre, fila, columna) is string);
    }

    /// <summary>
    /// Las celdas forzables de una hoja (las que se ven en la app: sin renglones ni columnas ocultos),
    /// y las deja escribir en el calculo (LibroCalculo.PermitirForzar). Para la prueba y el inventario;
    /// la app las marca al armarse (AppDeHoja.Armar).
    /// </summary>
    public static IReadOnlyList<(int Fila, int Columna)> De(LibroCalculo calc, LibroConFormato formato, string hoja)
    {
        var res = new List<(int Fila, int Columna)>();

        if (formato.Hoja(hoja) is not { } hf)
        {
            return res;
        }

        var area = TablaDeHoja.RangoDeVista(formato, hf) ?? new RangoCeldas(1, 1, 1, 1);
        var columnas = Enumerable.Range(area.Columna1, area.Columnas)
            .Where(c => !hf.ColumnasOcultas.Contains(c) && hf.AnchoColumna(c) > 0.01).ToList();
        var filas = Enumerable.Range(area.Fila1, area.Filas)
            .Where(f => !hf.FilasOcultas.Contains(f) && hf.AltoFila(f) >= 0.5).ToList();
        var color = Colores(calc, formato, hf, filas, columnas).Forzar;

        foreach (var f in filas)
        {
            foreach (var c in columnas)
            {
                if (Es(calc, formato, hf, color, f, c))
                {
                    res.Add((f, c));
                    calc.PermitirForzar(hf.Nombre, f, c);
                }
            }
        }

        return res;
    }
}
