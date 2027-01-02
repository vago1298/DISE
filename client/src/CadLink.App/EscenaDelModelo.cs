using CadLink.Cad.PlanoEstructural;
using CadLink.Etabs;
using CadLink.Memorias.Vista3D;

namespace CadLink.App;

// ============================================================================
//  DEL MODELO DE ETABS A LA ESCENA DEL VISOR 3D
//
//  Pasa cada ElementoEtabs a una Pieza3D (CadLink.Memorias.Vista3D), que es lo que lee
//  EscenaVista3D.Json. Lo unico que se calcula aqui es el CONTORNO de la seccion, y con las mismas
//  funciones del plano y de la planta (SeccionEnPlanta.Contorno, Hueco, EsRedonda y RadioInterior):
//  asi la columna en I que se ve en el 3D es la que se dibuja en AutoCAD. Todo lo demas —el triedro de
//  la barra, el punto de insercion, los respaldos de las medidas— lo resuelve EscenaVista3D, que se
//  prueba en Linux (tools/prueba-memorias, seccion [30]).
//
//  Sin nada de WPF a proposito: se compila en tools/prueba-app-compila.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Arma la escena del visor 3D a partir del modelo leído de ETABS o SAP2000.</summary>
public static class EscenaDelModelo
{
    /// <summary>El JSON de la escena de todo el modelo (los filtros y el corte los aplica la página).</summary>
    public static string Json(ModeloEtabs? modelo) =>
        EscenaVista3D.Json(modelo is null ? Enumerable.Empty<Pieza3D>() : modelo.Elementos.Select(Pieza));

    /// <summary>
    /// El modelo para las vistas de la memoria (2.1.1 y 2.2.1, ronda 25): las mismas piezas del visor con el tipo de su material
    /// («tipos»: el eMatType de cada material, MaterialesCsi.Tipos). «leido»: cuando se leyo, como se dice en la memoria.
    /// </summary>
    public static ModeloParaVistas ParaLaMemoria(ModeloEtabs modelo, IReadOnlyDictionary<string, int> tipos, string leido)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        ArgumentNullException.ThrowIfNull(tipos);
        var m = new ModeloParaVistas
        {
            Programa = string.IsNullOrWhiteSpace(modelo.Programa) ? "ETABS" : modelo.Programa,
            Modelo = string.IsNullOrWhiteSpace(modelo.Archivo) ? string.Empty : System.IO.Path.GetFileName(modelo.Archivo),
            Leido = leido,
        };

        foreach (var el in modelo.Elementos)
        {
            var p = Pieza(el);
            p.TipoMaterial = tipos.TryGetValue(el.Material ?? string.Empty, out var t) ? ModeloParaVistas.NombreDelTipo(t) : string.Empty;
            m.Piezas.Add(p);
        }

        return m;
    }

    /// <summary>Un elemento del modelo como pieza del visor.</summary>
    public static Pieza3D Pieza(ElementoEtabs el)
    {
        var p = new Pieza3D
        {
            Tipo = el.Clase switch
            {
                ClaseElemento.Columna => TipoPieza3D.Columna,
                ClaseElemento.Trabe => TipoPieza3D.Trabe,
                ClaseElemento.Diagonal => TipoPieza3D.Diagonal,
                ClaseElemento.Muro => TipoPieza3D.Muro,
                _ => TipoPieza3D.Losa
            },
            Id = el.Etiqueta,
            Nivel = el.Story,
            Seccion = el.Seccion,
            Dimensiones = el.Dimensiones,
            X1 = el.X1,
            Y1 = el.Y1,
            Z1 = el.Z1,
            X2 = el.X2,
            Y2 = el.Y2,
            Z2 = el.Z2,
            MovidoZI = el.MovidoZI,
            MovidoZJ = el.MovidoZJ,
            Ancho = el.AnchoM,
            Peralte = el.PeralteM,
            AnguloGrados = el.AnguloGrados,
            Forma = el.Forma,
            Material = el.Material,
            Notas = el.Notas,
        };

        if (el.Vertices3D.Count >= 3 || el.Clase is ClaseElemento.Muro or ClaseElemento.Losa)
        {
            p.Vertices3D.AddRange(el.Vertices3D);
            return p;
        }

        // La seccion de la barra: la misma de la planta (DibujarColumnaEnPlanta) y del plano.
        if (SeccionEnPlanta.EsRedonda(el.Forma))
        {
            p.Redonda = true;
            p.RadioInterior = SeccionEnPlanta.RadioInterior(el.Forma, el.AnchoM, el.ParedM);
        }
        else
        {
            p.Contorno = SeccionEnPlanta.Contorno(el.Forma, el.AnchoM, el.PeralteM, el.PatinM, el.AlmaM, el.ParedM);
            p.Hueco = SeccionEnPlanta.Hueco(el.Forma, el.AnchoM, el.PeralteM, el.ParedM);
        }

        return p;
    }
}
