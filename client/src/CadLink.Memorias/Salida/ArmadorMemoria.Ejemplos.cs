using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  LAS SECCIONES CON LOS DATOS DE EJEMPLO DE SU PLANTILLA NO VAN EN LA MEMORIA
//
//  «La memoria debe llevar siempre una seccion del modelo, ninguna de ejemplo.» Una seccion cuyo libro
//  todavia tiene los datos de ejemplo de su plantilla de Plantillas/Hojas (la regla esta en
//  Proyecto/DatosDeEjemplo.cs) no lleva sus calculos: si no tiene nada mas (texto, figuras, «aparece
//  siempre»), no sale ni ocupa numero, en la vista previa, en el Word, en el indice y en la lista de la
//  ventana. En la vista previa queda un aviso donde iria («4.2 DISEÑO DE TRABES DE CONCRETO · Trabe 1:
//  tiene los datos de ejemplo de la plantilla; no va en la memoria hasta que la llenes o la diseñes
//  desde ETABS»); el Word no lleva avisos.
//
//  Lo que Excel tiene en pantalla cuenta: si el libro esta abierto en Excel y ya se escribio algun dato
//  (aunque no se haya guardado), sale, como sale todo lo demas de Excel en vivo.
//
//  «Si algun dia usas a proposito los valores de ejemplo de una plantilla para un proyecto, ¿agrego una casilla
//  "usar estos datos" para que si salga en la memoria?» — «si, hazlo asi». Con la casilla de la seccion
//  (FuenteExcel.UsarDatosDeEjemplo, «Usar estos datos en la memoria» en la ventana) la seccion sale como
//  cualquier otra, sin aviso. Es de cada seccion: cada copia de un libro (cada trabe) la lleva aparte.
//
//  Sin CarpetaPlantillas (null) no se revisa nada y todo sale como antes.
// ============================================================================

public sealed partial class ArmadorMemoria
{
    /// <summary>
    /// La carpeta de los libros de la empresa (Plantillas/Hojas de CadLink): contra ellos se ve si una seccion todavia tiene
    /// los datos de ejemplo. Null = no se revisa (todo sale como antes).
    /// </summary>
    public string? CarpetaPlantillas { get; set; }

    /// <summary>El aviso de una seccion con los datos de ejemplo, despues de su nombre («4.2 … · Trabe 1: »).</summary>
    public const string TextoDeEjemplo = "tiene los datos de ejemplo de la plantilla; no va en la memoria hasta que la llenes o la diseñes desde ETABS.";

    /// <summary>
    /// La seccion trae un libro que todavia tiene los datos de ejemplo de su plantilla (DatosDeEjemplo): sus calculos no
    /// salen. False sin CarpetaPlantillas, sin libro, sin hojas, o si no se sabe de que plantilla salio.
    /// </summary>
    /// <remarks>Con «Usar estos datos en la memoria» (FuenteExcel.UsarDatosDeEjemplo) es false: la seccion sale.</remarks>
    public bool EsDeEjemplo(SeccionMemoria s) => EsDeEjemplo(s, null);

    /// <summary>
    /// El libro de la seccion todavia tiene los datos de ejemplo de su plantilla, este o no marcada «Usar estos datos en la
    /// memoria»: para que la ventana muestre esa casilla.
    /// </summary>
    public bool TieneDatosDeEjemplo(SeccionMemoria s) => EsDeEjemplo(s, null, conLaCasilla: false);

    private bool EsDeEjemplo(SeccionMemoria s, IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>>? vivos,
        bool conLaCasilla = true)
    {
        ArgumentNullException.ThrowIfNull(s);

        // «Usar estos datos en la memoria»: sale con los datos de ejemplo, como cualquier otro libro.
        if (conLaCasilla && s.Fuente is { UsarDatosDeEjemplo: true })
        {
            return false;
        }

        if (CarpetaPlantillas is null || s.Fuente is not { Archivo.Length: > 0, Hojas.Count: > 0 } f
            || DatosDeEjemplo.PlantillaDe(s, CarpetaPlantillas) is not { } plantilla)
        {
            return false;
        }

        var ruta = ArchivoMemoria.Absoluta(Carpeta, f.Archivo);

        if (!DatosDeEjemplo.EsElEjemplo(ruta, plantilla))
        {
            return false;
        }

        // Abierto en Excel con algun dato escrito y sin guardar: ya no es el ejemplo.
        return vivos is null || !HayDatosEnVivo(ruta, vivos);
    }

    /// <summary>¿Lo que Excel tiene en pantalla trae algun dato distinto del archivo (en una celda sin formula)?</summary>
    private bool HayDatosEnVivo(string ruta, IReadOnlyDictionary<string, IReadOnlyDictionary<(int Fila, int Columna), object?>> vivos)
    {
        var enVivo = DatosEnVivo(ruta, vivos);

        if (enVivo.Count == 0 || Libro(ruta, out _) is not { } libro)
        {
            return false;
        }

        foreach (var ((h, f, c), v) in enVivo)
        {
            if (libro.Hoja(h) is not { } hoja)
            {
                continue;
            }

            var hay = hoja.Celdas.TryGetValue((f, c), out var cel);

            if (hay && cel.EsFormula)
            {
                continue;
            }

            var valor = v switch
            {
                int i => (double)i,
                long l => l,
                float x => x,
                decimal d => (double)d,
                _ => v,
            };

            if (!Calculo.LibroCalculo.Iguales(hay ? cel.Valor : null, valor))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Lo que sale en el documento: como EditorMemoria.Visibles, sin las secciones que solo traen un libro de ejemplo.</summary>
    public List<SeccionMemoria> Visibles(ProyectoMemoria p) => EditorMemoria.Visibles(p, EsDeEjemplo);

    /// <summary>
    /// El numero de cada seccion que sale, como lo pone la memoria (sin las de ejemplo): para la lista de la ventana. Igual a
    /// EditorMemoria.NumerarVisibles si no hay CarpetaPlantillas.
    /// </summary>
    public Dictionary<SeccionMemoria, string> Numeros(ProyectoMemoria p) => EditorMemoria.NumerarVisibles(p, EsDeEjemplo);

    /// <summary>
    /// Los avisos de las secciones de ejemplo que no salen, cada uno antes de la seccion que sale despues de ella (null: al
    /// final del documento). «candidatas»: lo que saldria contando los ejemplos; «visibles»: lo que sale.
    /// </summary>
    private Dictionary<SeccionMemoria, List<string>> AvisosDeEjemplo(ProyectoMemoria p, IReadOnlyList<SeccionMemoria> candidatas,
        IReadOnlyList<SeccionMemoria> visibles, IReadOnlySet<SeccionMemoria> ejemplo, IReadOnlyDictionary<SeccionMemoria, string> numeros,
        List<string> alFinal)
    {
        var res = new Dictionary<SeccionMemoria, List<string>>();
        var salen = visibles.ToHashSet();
        var pendientes = new List<string>();

        // Las copias de cada libro contando las de ejemplo, para decir «Trabe 1» y el numero de la seccion donde iria.
        var copias = EditorMemoria.Copias(candidatas);
        var capitulo = string.Empty;

        foreach (var s in candidatas)
        {
            if (Math.Clamp(s.Nivel, 1, 3) == 1)
            {
                capitulo = numeros.TryGetValue(s, out var nc) ? nc : string.Empty;
            }

            if (salen.Contains(s))
            {
                if (pendientes.Count > 0)
                {
                    res[s] = pendientes;
                    pendientes = new List<string>();
                }

                continue;
            }

            if (ejemplo.Contains(s))
            {
                pendientes.Add(NombreDeEjemplo(p, s, copias, numeros, capitulo) + ": " + TextoDeEjemplo);
            }
        }

        alFinal.AddRange(pendientes);
        return res;
    }

    /// <summary>
    /// Como se llama en el aviso una seccion de ejemplo: «4.2 DISEÑO DE TRABES DE CONCRETO · Trabe 1» si es copia de un libro
    /// que sale (el numero de su seccion), o «Capítulo 4 · DISEÑO DE TRABES DE CONCRETO» si no ocupa numero.
    /// </summary>
    private static string NombreDeEjemplo(ProyectoMemoria p, SeccionMemoria s, IReadOnlyDictionary<SeccionMemoria, CopiaDeLibro> copias,
        IReadOnlyDictionary<SeccionMemoria, string> numeros, string capitulo)
    {
        var titulo = Campos.Sustituir(s.Titulo, p.Datos).Trim();

        if (!copias.TryGetValue(s, out var copia))
        {
            return (capitulo.Length > 0 ? $"Capítulo {capitulo} · " : string.Empty) + titulo;
        }

        var sub = !string.IsNullOrWhiteSpace(s.Subtitulo)
            ? Campos.Sustituir(s.Subtitulo, p.Datos).Trim()
            : $"{CopiasDeUnLibro.Elemento(s.Plantilla)} {copia.Orden + 1}";

        // El numero de la seccion de su libro, si alguna de sus copias sale.
        var deSuLibro = copias.Where(x => ReferenceEquals(x.Value.Cabeza, copia.Cabeza)).Select(x => x.Key)
            .Select(x => numeros.TryGetValue(x, out var n) ? n : null).FirstOrDefault(n => n is not null);
        var cabeza = Campos.Sustituir(copia.Cabeza.Titulo, p.Datos).Trim();
        return deSuLibro is not null
            ? $"{deSuLibro} {cabeza} · {sub}"
            : (capitulo.Length > 0 ? $"Capítulo {capitulo} · " : string.Empty) + $"{cabeza} · {sub}";
    }
}
