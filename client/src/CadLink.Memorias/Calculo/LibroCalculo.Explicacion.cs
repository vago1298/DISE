namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LO QUE EL CALCULO LE PRESTA A «¿DE DONDE SALE?» (ExplicacionDeHoja)
//
//  La hoja como app explica cada resultado con su formula en palabras, resalta lo que mueve cada
//  dato y dibuja la D/C de cada revision. Para eso necesita lo que el calculo ya tiene leido: el
//  arbol de la formula de una celda (el mismo que evalua, con lo que se movio si es copia de una
//  compartida), evaluar un pedazo del arbol (los dos lados de la comparacion de una revision) y
//  que hojas usan a que hojas. Aqui solo se presta lo que ya hay: no cambia como calcula.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public sealed partial class LibroCalculo
{
    /// <summary>Corre en el hilo de pila grande del calculo (una cadena de miles de celdas no la desborda).</summary>
    internal T EnPilaGrande<T>(Func<T> f) => EnPila(f);

    /// <summary>
    /// El arbol de la formula de una celda y su contexto (lo que se movio desde donde se leyo), o
    /// null si no tiene formula o si su formula no se entiende (conserva lo que guardo Excel).
    /// </summary>
    internal (Nodo Arbol, Contexto Contexto)? FormulaDeCelda(HojaCalculo h, int f, int c)
    {
        if (!h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) || !cel.Formula)
        {
            return null;
        }

        Preparar(h, cel, f, c);
        return cel.Arbol is null ? null : (cel.Arbol, new Contexto(h, f, c, cel.DF, cel.DC, cel.Matricial));
    }

    /// <summary>El arbol de la formula del libro de una celda forzada a mano (LibroCalculo.Forzar.cs), o null.</summary>
    internal (Nodo Arbol, Contexto Contexto)? FormulaForzadaDeCelda(HojaCalculo h, int f, int c) =>
        h.Celdas.TryGetValue(HojaCalculo.Clave(f, c), out var cel) && cel.DelLibro is { } t && ArbolDeForzada(t) is { } a
            ? (a, new Contexto(h, f, c, 0, 0, false))
            : null;

    /// <summary>
    /// El valor de un pedazo de una formula en la celda de su contexto, como lo usaria la formula:
    /// un rango se vuelve la celda del mismo renglon (o su primer valor), una matriz su primer valor.
    /// </summary>
    internal object? EvaluarParte(Nodo n, in Contexto c)
    {
        try
        {
            var v = Escalar(n.Evaluar(this, c), c);

            if (v is Rango r)
            {
                v = r.EsCelda ? ValorCelda(r.Hoja, r.F1, r.C1) : CeldaImplicita(r, c);
            }

            if (v is Matriz m)
            {
                v = m.Filas > 0 && m.Columnas > 0 ? m.V[0, 0] : null;
            }

            return v;
        }
        catch (Exception ex) when (ex is InvalidCastException or IndexOutOfRangeException or ArgumentException or OverflowException or FormatException)
        {
            return ErroresExcel.Valor;
        }
    }

    /// <summary>
    /// Cambia cuando cambian las formulas del libro: el juego de celdas que usan las formulas
    /// (EsDato) se vuelve a armar cuando una macro escribe o quita una formula, y los nombres que
    /// define una macro se cuentan. Con la misma huella, lo que se saco de las formulas sigue al dia.
    /// </summary>
    internal (object Usadas, int Nombres) HuellaDeFormulas()
    {
        _usadas ??= EnPila(CeldasUsadas);
        return (_usadas, _nombresDeMacro.Count);
    }

    private (object Usadas, int Nombres) _huellaDeHojas;
    private Dictionary<HojaCalculo, HashSet<HojaCalculo>>? _hojasQueUsa;

    /// <summary>
    /// Que hojas usa cada hoja en sus formulas (tambien por los nombres definidos): con esto, lo que
    /// sigue la red de una hoja no entra en las hojas que no pueden volver a ella (el RESUMEN que
    /// cuenta las demas no hace recorrer medio libro). Se arma una vez por huella de las formulas.
    /// </summary>
    internal IReadOnlyDictionary<HojaCalculo, HashSet<HojaCalculo>> HojasQueUsa()
    {
        var huella = HuellaDeFormulas();

        if (_hojasQueUsa is not null && ReferenceEquals(_huellaDeHojas.Usadas, huella.Usadas) && _huellaDeHojas.Nombres == huella.Nombres)
        {
            return _hojasQueUsa;
        }

        var res = EnPila(() =>
        {
            var porArbol = new Dictionary<Nodo, List<HojaCalculo?>>(ReferenceEqualityComparer.Instance);
            var porNombre = new Dictionary<string, List<HojaCalculo?>>(StringComparer.Ordinal);
            var grafo = new Dictionary<HojaCalculo, HashSet<HojaCalculo>>();

            // Las hojas que nombra un arbol (null: la de la formula); los nombres se siguen una vez.
            void Juntar(Nodo? n, HojaCalculo hoja, List<HojaCalculo?> acum)
            {
                switch (n)
                {
                    case NReferencia r:
                        acum.Add(r.Hoja);
                        break;
                    case NNombre nn:
                        var h = nn.Hoja ?? hoja;
                        var llave = h.Indice + "|" + nn.Nombre;

                        if (!porNombre.TryGetValue(llave, out var deNombre))
                        {
                            deNombre = new List<HojaCalculo?>();
                            porNombre[llave] = deNombre;
                            Juntar(ArbolDeNombre(nn.Nombre, h), h, deNombre);
                        }

                        // Lo que el nombre dice sin hoja es de la hoja de la formula (como al evaluarlo).
                        acum.AddRange(deNombre);
                        break;
                    case NFuncion f:
                        foreach (var a in f.Args)
                        {
                            Juntar(a, hoja, acum);
                        }

                        break;
                    case NBinario b:
                        Juntar(b.A, hoja, acum);
                        Juntar(b.B, hoja, acum);
                        break;
                    case NUnario u:
                        Juntar(u.A, hoja, acum);
                        break;
                    case NEntre e:
                        Juntar(e.A, hoja, acum);
                        Juntar(e.B, hoja, acum);
                        break;
                }
            }

            foreach (var h in _hojas)
            {
                var usa = new HashSet<HojaCalculo>();

                foreach (var (k, cel) in h.Celdas)
                {
                    if (!cel.Formula)
                    {
                        continue;
                    }

                    var (f, c) = HojaCalculo.DeClave(k);
                    Preparar(h, cel, f, c);

                    if (cel.Arbol is not { } arbol)
                    {
                        continue;
                    }

                    if (!porArbol.TryGetValue(arbol, out var hojas))
                    {
                        hojas = new List<HojaCalculo?>();
                        Juntar(arbol, h, hojas);
                        porArbol[arbol] = hojas.Distinct().ToList();
                    }

                    foreach (var x in hojas)
                    {
                        var destino = x ?? h;

                        if (!destino.Externa && !ReferenceEquals(destino, h))
                        {
                            usa.Add(Hoja(destino.Nombre) ?? destino);
                        }
                    }
                }

                grafo[h] = usa;
            }

            return grafo;
        });

        _hojasQueUsa = res;
        _huellaDeHojas = huella;
        return res;
    }
}
