using CadLink.Memorias.Proyecto;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EL SUBTITULO DE CADA COPIA DE UN LIBRO DENTRO DE SU SECCION
//
//  Las copias de un mismo libro en los capitulos 3, 4 y 5 salen en una sola seccion (ver
//  Proyecto/CopiasDeUnLibro.cs). Cada una lleva un subtitulo sin numero que la distingue, en este orden:
//    1. el que se le puso a la copia (SeccionMemoria.Subtitulo; lo pone, por ejemplo, el boton que diseña
//       todas las trabes de ETABS, una copia por trabe);
//    2. el titulo de la copia, si se le cambio (ni el de la primera copia ni el del catalogo): asi una
//       memoria de antes con «DISEÑO DE TRABES DE CONCRETO (EJE B)» lo conserva como subtitulo;
//    3. lo que dice su hoja: el nombre y las medidas del elemento («Trabe T-1 (25 × 50 cm)»,
//       «Zapata Z-1 CENTRAL: 2.60 × 2.90 m»; CopiasDeUnLibro.Nombre);
//    4. el elemento y su lugar: «Trabe 1», «Trabe 2».
//  Si dos copias dirian lo mismo (un libro copiado sin cambiarle el nombre), la segunda lleva su lugar
//  entre parentesis: «Zapata Z-1 CENTRAL: 2.60 × 2.90 m (2)».
// ============================================================================

public sealed partial class ArmadorMemoria
{
    /// <summary>
    /// El subtitulo de cada copia de los libros que van varias veces en una seccion de la memoria (las que
    /// salen). Para la lista de la ventana: «4.2 DISEÑO DE TRABES DE CONCRETO · Trabe T-2 (25 × 50 cm)».
    /// </summary>
    public Dictionary<SeccionMemoria, string> Subtitulos(ProyectoMemoria p)
    {
        ArgumentNullException.ThrowIfNull(p);
        var visibles = Visibles(p);
        return Subtitulos(p, visibles, EditorMemoria.Copias(visibles));
    }

    private Dictionary<SeccionMemoria, string> Subtitulos(ProyectoMemoria p, IReadOnlyList<SeccionMemoria> visibles,
        IReadOnlyDictionary<SeccionMemoria, CopiaDeLibro> copias)
    {
        var res = new Dictionary<SeccionMemoria, string>();

        foreach (var grupo in visibles.Where(copias.ContainsKey).GroupBy(s => copias[s].Cabeza))
        {
            var cabeza = grupo.Key;
            var entrada = CatalogoMemoria.Buscar(cabeza.Plantilla);
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var s in grupo)
            {
                var k = copias[s].Orden;
                var t = Subtitulo(p, s, cabeza, entrada, k);

                if (!usados.Add(t))
                {
                    t = $"{t} ({k + 1})";
                    usados.Add(t);
                }

                res[s] = t;
            }
        }

        return res;
    }

    private string Subtitulo(ProyectoMemoria p, SeccionMemoria s, SeccionMemoria cabeza, HojaCatalogo? entrada, int orden)
    {
        if (!string.IsNullOrWhiteSpace(s.Subtitulo))
        {
            return Campos.Sustituir(s.Subtitulo, p.Datos).Trim();
        }

        var titulo = s.Titulo.Trim();

        if (orden > 0 && titulo.Length > 0 && !string.Equals(titulo, cabeza.Titulo.Trim(), StringComparison.OrdinalIgnoreCase)
            && !string.Equals(titulo, entrada?.Titulo, StringComparison.OrdinalIgnoreCase))
        {
            return Campos.Sustituir(titulo, p.Datos).Trim();
        }

        if (s.Fuente is { Archivo.Length: > 0 } f && Libro(ArchivoMemoria.Absoluta(Carpeta, f.Archivo), out _) is { } libro
            && CopiasDeUnLibro.Nombre(s.Plantilla, libro, f.Hojas.Where(h => h.Grafico is null).Select(h => h.Nombre).ToList()) is { } nombre)
        {
            return nombre;
        }

        return $"{CopiasDeUnLibro.Elemento(s.Plantilla)} {orden + 1}";
    }
}
