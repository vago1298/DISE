using System.Text.RegularExpressions;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LAS HOJAS QUE AGREGA, COPIA, BORRA O RENOMBRA UNA MACRO
//
//  Lo que pidio el usuario: «todas las macros que vengan de Excel ... se deben adecuar para que solo
//  se ejecuten directamente en CadLink, sin abrir pestañas de Excel». Varias macros de los libros de
//  la empresa hacen hojas: las irregularidades del libro de sismo dejan una copia de la tabla en la
//  hoja oculta IREG_RESPALDO (borran la anterior y copian la hoja) y miden el alto de un texto en una
//  hoja que agregan y borran enseguida (tmpMedidaAlto); Rev. Muros agrega «GRAFICAS P-M» si no esta.
//
//  Como Excel:
//    - Worksheets.Add pone una hoja en blanco antes de la activa (o donde digan Before / After) y la
//      deja activa; se llama «HojaN» con el primer numero que no tenga otra;
//    - ws.Copy Before/After pone una copia con todo (valores, formulas, formato) y la deja activa; se
//      llama «Nombre (2)»;
//    - ws.Delete la quita; las formulas que la leian dan #¡REF!;
//    - ws.Name = … la renombra, y las formulas y nombres que la leian la siguen (con el nombre nuevo).
//  Aqui solo cambia el calculo (el orden y las celdas); EscritorLibro.Estructura las pone en el archivo
//  al guardar (la parte de la hoja nueva, sus dibujos y botones copiados, workbook.xml y los nombres
//  locales en su lugar nuevo). El Indice de cada hoja no cambia mientras el libro esta abierto: los
//  nombres locales se siguen buscando con el, y al guardar se pone el lugar que queda.
// ============================================================================

public sealed partial class LibroCalculo
{
    private readonly List<(string Nombre, string Parte)> _hojasBorradas = new();
    private int _siguienteIndice = -1;

    /// <summary>Las hojas del archivo que borro una macro (su nombre al leerlas y su parte): EscritorLibro las quita al guardar.</summary>
    internal IReadOnlyList<(string Nombre, string Parte)> HojasBorradas => _hojasBorradas;

    /// <summary>Los nombres con que se leyeron las hojas del archivo que una macro renombro (parte → nombre de antes).</summary>
    internal Dictionary<string, string> NombresDeAntes { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Una macro agrego, copio, borro, renombro o movio hojas, y falta guardarlo.</summary>
    internal bool CambioLaEstructura { get; private set; }

    /// <summary>
    /// Una hoja nueva en el lugar «posicion» (desde 0) de las hojas del libro: en blanco, o copia de «copiaDe»
    /// (sus valores y formulas; el formato lo copia quien llama, que lo tiene). Devuelve la hoja.
    /// </summary>
    internal HojaCalculo AgregarHoja(string nombre, int posicion, HojaCalculo? copiaDe)
    {
        if (Hoja(nombre) is not null)
        {
            throw new InvalidOperationException($"Ya hay una hoja «{nombre}».");
        }

        if (_siguienteIndice < 0)
        {
            _siguienteIndice = _hojas.Count == 0 ? 0 : _hojas.Max(h => h.Indice) + 1;
        }

        var nueva = new HojaCalculo(nombre, _siguienteIndice++, null, externa: false)
        {
            Plantilla = copiaDe is null ? string.Empty : copiaDe.Plantilla ?? copiaDe.Parte ?? string.Empty,
        };

        if (copiaDe is not null)
        {
            foreach (var (k, c) in copiaDe.Celdas)
            {
                var (f, col) = HojaCalculo.DeClave(k);
                var texto = c.Formula ? TextoDeFormula(copiaDe, f, col)?[1..] : null;

                // La copia lleva cada formula escrita completa (las de una formula compartida, la suya): asi
                // se guarda sin depender de la primera celda de la de origen. Las que CadLink no calcula
                // (Fija) conservan el resultado de Excel.
                nueva.Celdas[k] = new Celda
                {
                    Valor = c.Valor,
                    Formula = c.Formula && texto is not null,
                    Texto = texto,
                    Matricial = c.Matricial,
                    Fija = c.Fija || (c.Formula && texto is null),
                    Generacion = -1,
                    Editada = true,
                    DelLibro = c.DelLibro,
                };
            }

            nueva.MaxFila = copiaDe.MaxFila;
            nueva.MaxColumna = copiaDe.MaxColumna;
            nueva.Listas.AddRange(copiaDe.Listas);
            nueva.Forzables = copiaDe.Forzables is null ? null : new HashSet<long>(copiaDe.Forzables);
        }

        _hojas.Insert(Math.Clamp(posicion, 0, _hojas.Count), nueva);
        _porNombre[nombre] = nueva;
        Estructura();
        return nueva;
    }

    /// <summary>Quita la hoja: las formulas que la leian se vuelven a leer y dan #¡REF!, como en Excel.</summary>
    internal void BorrarHoja(HojaCalculo h)
    {
        if (!_hojas.Remove(h))
        {
            return;
        }

        _porNombre.Remove(h.Nombre);

        foreach (var k in _datos.Keys.Where(k => k.Hoja == h.Nombre).ToList())
        {
            _datos.Remove(k);
        }

        if (h.Parte is not null && h.Plantilla is null)
        {
            _hojasBorradas.Add((NombresDeAntes.TryGetValue(h.Parte, out var antes) ? antes : h.Nombre, h.Parte));
        }

        // Los nombres locales de la hoja se van con ella.
        foreach (var k in _nombresLocales.Keys.Where(k => k.Hoja == h.Indice).ToList())
        {
            _nombresLocales.Remove(k);
        }

        foreach (var k in _nombresLocalesSinMayusculas.Keys.Where(k => k.Hoja == h.Indice).ToList())
        {
            _nombresLocalesSinMayusculas.Remove(k);
        }

        _nombresDeMacro.RemoveAll(n => n.Hoja == h.Indice);

        // Las formulas de las demas hojas que la leian quedan con #¡REF! en su lugar, como las deja Excel (y asi se guardan).
        var rx = new Regex("(?:'" + Regex.Escape(h.Nombre.Replace("'", "''")) + "'|(?<![\\p{L}\\p{N}_.'\\]])" + Regex.Escape(h.Nombre) + ")!\\$?[A-Za-z]{1,3}\\$?\\d+(?::\\$?[A-Za-z]{1,3}\\$?\\d+)?",
            RegexOptions.IgnoreCase);

        foreach (var hoja in _hojas)
        {
            foreach (var c in hoja.Celdas.Values)
            {
                if (c.Formula && c.Texto is { } t && t.Contains(h.Nombre, StringComparison.OrdinalIgnoreCase) && rx.Replace(t, "#REF!") is var n && n != t)
                {
                    c.Texto = n;
                    c.Editada = true;
                }
            }
        }

        Releer();
        Estructura();
    }

    /// <summary>Le cambia el nombre; las formulas y nombres del libro que la leian se quedan con el nuevo (como en Excel).</summary>
    internal void RenombrarHoja(HojaCalculo h, string nuevo)
    {
        if (string.Equals(h.Nombre, nuevo, StringComparison.Ordinal))
        {
            return;
        }

        if (Hoja(nuevo) is { } otra && !ReferenceEquals(otra, h))
        {
            throw new InvalidOperationException($"Ya hay una hoja «{nuevo}».");
        }

        var viejo = h.Nombre;

        // Los datos de CadLink de la hoja (LibroCalculo.Datos.cs) siguen a la hoja.
        foreach (var k in _datos.Keys.Where(k => k.Hoja == viejo).ToList())
        {
            _datos[(nuevo, k.Nombre)] = _datos[k];
            _datos.Remove(k);
        }

        if (h.Parte is not null && h.Plantilla is null)
        {
            NombresDeAntes.TryAdd(h.Parte, viejo);
        }

        _porNombre.Remove(viejo);
        h.Nombre = nuevo;
        _porNombre[nuevo] = h;

        // Las formulas de todas las hojas que la nombran («'IRREG (2)'!B5» → «IRREG_RESPALDO!B5»).
        foreach (var hoja in _hojas)
        {
            foreach (var (k, c) in hoja.Celdas)
            {
                if (c.Formula && c.Texto is { } t && t.Contains(viejo, StringComparison.OrdinalIgnoreCase))
                {
                    var n = CambiarHojaEnFormula(t, viejo, nuevo);

                    if (n != t)
                    {
                        c.Texto = n;
                        c.Editada = true;
                    }
                }

                if (c.DelLibro is { } d && d.Contains(viejo, StringComparison.OrdinalIgnoreCase))
                {
                    c.DelLibro = CambiarHojaEnFormula(d, viejo, nuevo);
                }
            }
        }

        foreach (var k in _nombres.Keys.ToList())
        {
            _nombres[k] = CambiarHojaEnFormula(_nombres[k], viejo, nuevo);
        }

        foreach (var k in _nombresSinMayusculas.Keys.ToList())
        {
            _nombresSinMayusculas[k] = CambiarHojaEnFormula(_nombresSinMayusculas[k], viejo, nuevo);
        }

        foreach (var k in _nombresLocales.Keys.ToList())
        {
            _nombresLocales[k] = CambiarHojaEnFormula(_nombresLocales[k], viejo, nuevo);
        }

        foreach (var k in _nombresLocalesSinMayusculas.Keys.ToList())
        {
            _nombresLocalesSinMayusculas[k] = CambiarHojaEnFormula(_nombresLocalesSinMayusculas[k], viejo, nuevo);
        }

        Releer();
        Estructura();
    }

    /// <summary>La mueve al lugar «posicion» (desde 0) de las hojas del libro (ws.Move).</summary>
    internal void MoverHoja(HojaCalculo h, int posicion)
    {
        if (!_hojas.Remove(h))
        {
            return;
        }

        _hojas.Insert(Math.Clamp(posicion, 0, _hojas.Count), h);
        Estructura();
    }

    /// <summary>«'Hoja vieja'!A1» y «Vieja!A1» con el nombre nuevo (entre comillas si lo necesita).</summary>
    internal static string CambiarHojaEnFormula(string formula, string viejo, string nuevo)
    {
        var citado = Citar(nuevo);
        var t = Regex.Replace(formula, "'" + Regex.Escape(viejo.Replace("'", "''")) + "'!", citado + "!", RegexOptions.IgnoreCase);
        return Regex.Replace(t, "(?<![\\w.'\\]])" + Regex.Escape(viejo) + "!", citado + "!", RegexOptions.IgnoreCase);
    }

    /// <summary>El nombre de la hoja como va en una formula: entre comillas si no es solo letras, numeros y «_».</summary>
    internal static string Citar(string hoja) =>
        Regex.IsMatch(hoja, "^[A-Za-z_][A-Za-z0-9_.]*$") && !Regex.IsMatch(hoja, "^[A-Za-z]{1,3}[0-9]+$") ? hoja : "'" + hoja.Replace("'", "''") + "'";

    /// <summary>Todas las formulas se vuelven a leer (una referencia a una hoja que ya no esta da #¡REF!).</summary>
    private void Releer()
    {
        foreach (var hoja in _hojas)
        {
            foreach (var c in hoja.Celdas.Values)
            {
                if (c.Formula && !c.Fija)
                {
                    if (c.Texto is null && c.Maestra is not null)
                    {
                        continue;
                    }

                    c.Arbol = null;
                    c.Preparada = false;
                    c.Generacion = -1;
                }
            }

            // Las copias de una formula compartida tambien: su arbol es el de la primera celda.
            foreach (var c in hoja.Celdas.Values.Where(c => c.Maestra is not null))
            {
                c.Arbol = null;
                c.Preparada = false;
                c.Generacion = -1;
            }
        }

        _arbolesNombre.Clear();
        _formas.Clear();
        _usadas = null;
    }

    private void Estructura()
    {
        CambioLaEstructura = true;
        TodoCambia();
        _cambiosSinGuardar = true;
    }

    /// <summary>Despues de guardar: lo de las hojas ya esta en el archivo.</summary>
    internal void EstructuraGuardada()
    {
        _hojasBorradas.Clear();
        NombresDeAntes.Clear();
        CambioLaEstructura = false;

        foreach (var h in _hojas)
        {
            h.Plantilla = null;
        }
    }
}
