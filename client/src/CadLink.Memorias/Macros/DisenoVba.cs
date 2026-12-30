using CadLink.Memorias.Calculo;

namespace CadLink.Memorias.Macros;

// ============================================================================
//  EL MOTOR DE DISEÑO DE CADLINK DESDE UNA MACRO: CreateObject("CadLink.Diseno")
//
//  Los modulos que CadLink agrega en memoria a un libro (Macros/MacrosDeCadLink.cs) le piden al motor de
//  diseño (CadLink.Diseno) lo que una hoja no hace, como se le pide a ETABS lo que no esta en el libro:
//
//      Set motor = CreateObject("CadLink.Diseno")
//      Set r = motor.ProponerZapataAislada(Worksheets("ZAPATA AISLADA"), demandasDeDiseno, demandasDeServicio)
//      If r("Propuesta") Then ... r("B"), r("L"), r("h"), r("VarillaX"), r("SepX"), r("VarillaY"), r("SepY")
//
//      Set r = motor.ProponerTrabe(Worksheets("TRABE"))
//      If r("Propuesta") Then ... r("SupVarilla"), r("SupCantidad"), r("BastonIzq"), r("Estribo"), r("Ramas") ...
//
//  Lo da el interprete mismo (Interprete.CrearObjeto), sin la ventana: se prueba en cualquier maquina. No es
//  de Excel: alla el CreateObject da el error 429, pero esos modulos nunca estan en el libro ni corren en
//  Excel. Lo que devuelve es un Scripting.Dictionary, como lo leeria una macro.
// ============================================================================

/// <summary>CreateObject("CadLink.Diseno"): el dimensionamiento automático de CadLink para los módulos de CadLink.</summary>
public sealed class DisenoVba : ObjetoVba
{
    /// <summary>El nombre con que se crea.</summary>
    public const string Clase = "CadLink.Diseno";

    public override string Tipo => "CadLinkDiseno";

    public override bool Tiene(string miembro) =>
        string.Equals(miembro, "ProponerZapataAislada", StringComparison.OrdinalIgnoreCase) || string.Equals(miembro, "ProponerTrabe", StringComparison.OrdinalIgnoreCase);

    public override object? Leer(string miembro, ArgsVba args)
    {
        if (!Tiene(miembro))
        {
            throw NoAdmite(miembro);
        }

        return string.Equals(miembro, "ProponerTrabe", StringComparison.OrdinalIgnoreCase) ? ProponerTrabe(args) : ProponerZapataAislada(args);
    }

    /// <summary>
    /// ProponerTrabe(hoja): el armado del detallador de vigas de CadLink para la trabe que tiene ahora la hoja TRABE de TRABES DE
    /// CONCRETO - NTC 2023 (Calculo/PropuestaDeTrabe.cs). Devuelve un diccionario: «Propuesta» (si la hay), «Motivo» (si no),
    /// «SupVarilla» y «SupCantidad» (las corridas de esquina de arriba), «SupVarilla2» y «SupCantidad2» (las intermedias),
    /// «InfVarilla», «InfCantidad», «InfVarilla2» e «InfCantidad2» (las de abajo), «BastonIzq», «BastonDer» y «BastonInf» (la
    /// varilla de cada bastón, 0 si el motor no lo pide) con sus cantidades «BastonIzqN», «BastonDerN» y «BastonInfN», «Estribo»,
    /// «Ramas», «Piel» (0 si no lleva), «Estribos» («25-25-20»), «Cumple» y «Fallas» (lo que dijo el motor).
    /// </summary>
    private static DiccionarioVba ProponerTrabe(ArgsVba args)
    {
        if (args.Arg(0, "Hoja") is not IObjetoVba hoja)
        {
            throw new ErrorVba(13, "ProponerTrabe: el argumento es la hoja TRABE");
        }

        object? Valor(string celda) => Vba.Simple((hoja.Leer("Range", ArgsVba.De(celda)) as IObjetoVba)?.Leer("Value", ArgsVba.Ninguno));

        var p = PropuestaDeTrabeDeConcreto.Proponer(Valor);
        var r = new DiccionarioVba();

        void Poner(string clave, object? v) => r.Leer("Add", ArgsVba.De(clave, v));

        Poner("Propuesta", p.SePropuso);
        Poner("Motivo", p.Motivo);
        Poner("SupVarilla", p.Superior?.DiametroEsquina.Octavos ?? 0.0);
        Poner("SupCantidad", (double)(p.Superior?.NEsquina ?? 0));
        Poner("SupVarilla2", p.Superior?.DiametroIntermedias.Octavos ?? 0.0);
        Poner("SupCantidad2", (double)(p.Superior?.NIntermedias ?? 0));
        Poner("InfVarilla", p.Inferior?.DiametroEsquina.Octavos ?? 0.0);
        Poner("InfCantidad", (double)(p.Inferior?.NEsquina ?? 0));
        Poner("InfVarilla2", p.Inferior?.DiametroIntermedias.Octavos ?? 0.0);
        Poner("InfCantidad2", (double)(p.Inferior?.NIntermedias ?? 0));
        Poner("BastonIzq", p.BastonIzquierdo?.Diametro.Octavos ?? 0.0);
        Poner("BastonIzqN", (double)(p.BastonIzquierdo?.Cantidad ?? 0));
        Poner("BastonDer", p.BastonDerecho?.Diametro.Octavos ?? 0.0);
        Poner("BastonDerN", (double)(p.BastonDerecho?.Cantidad ?? 0));
        Poner("BastonInf", p.BastonCentral?.Diametro.Octavos ?? 0.0);
        Poner("BastonInfN", (double)(p.BastonCentral?.Cantidad ?? 0));
        Poner("Estribo", p.Estribo?.Octavos ?? 0.0);
        Poner("Ramas", (double)p.Ramas);
        Poner("Piel", p.Piel?.Octavos ?? 0.0);
        Poner("Estribos", p.Estribos);
        Poner("Cumple", p.Armado?.Cumple ?? false);
        Poner("Fallas", string.Join(" · ", p.Armado?.Fallas.Select(f => f.Concepto) ?? Enumerable.Empty<string>()));
        return r;
    }

    /// <summary>
    /// ProponerZapataAislada(hoja, diseño, servicio): la propuesta del motor para la zapata que tiene ahora la hoja ZAPATA AISLADA
    /// de ZAPATA AISLADA - NTC 2023 (sus nombres definidos za_...), con esas demandas: dos arreglos de Array(nombre, «SI»/«NO»,
    /// FC, P, Mx, My, Vx, Vy) en t y t·m (los de CadLinkZapatas.Demandas; lo que no es un arreglo así no cuenta). Devuelve un
    /// diccionario: «Propuesta» (si la hay y cumple con el motor), «Motivo» (si no), «Aviso» (si va con una varilla mayor que
    /// la del renglón), «B» y «L» (m), «h» (cm), «VarillaX», «SepX», «VarillaY» y «SepY» (cm), «Volumen» (m³), «Pasos» y «Fallas»
    /// (lo que dijo el motor).
    /// </summary>
    private static DiccionarioVba ProponerZapataAislada(ArgsVba args)
    {
        if (args.Arg(0, "Hoja") is not IObjetoVba hoja)
        {
            throw new ErrorVba(13, "ProponerZapataAislada: el primer argumento es la hoja ZAPATA AISLADA");
        }

        string? falta = null;

        object? Valor(string nombre)
        {
            try
            {
                return Vba.Simple((hoja.Leer("Range", ArgsVba.De(nombre)) as IObjetoVba)?.Leer("Value", ArgsVba.Ninguno));
            }
            catch (ErrorVba)
            {
                // Un libro de otra versión, sin ese nombre: no hay propuesta (abajo), en vez de detener la macro.
                falta ??= nombre;
                return null;
            }
        }

        var p = PropuestaDeZapataAislada.Proponer(Valor, Demandas(args.Arg(1, "Diseno")), Demandas(args.Arg(2, "Servicio")));

        if (falta is not null)
        {
            p = new PropuestaParaLaHoja { SePropuso = false, Motivo = $"la hoja ZAPATA AISLADA no tiene el nombre «{falta}» (es de otra versión del libro)" };
        }

        var r = new DiccionarioVba();

        void Poner(string clave, object? v) => r.Leer("Add", ArgsVba.De(clave, v));

        Poner("Propuesta", p.SePropuso);
        Poner("Motivo", p.Motivo);
        Poner("Aviso", p.Aviso);
        Poner("B", p.B);
        Poner("L", p.L);
        Poner("h", p.H);
        Poner("VarillaX", p.VarillaX);
        Poner("SepX", p.SeparacionX);
        Poner("VarillaY", p.VarillaY);
        Poner("SepY", p.SeparacionY);
        Poner("Volumen", p.Volumen);
        Poner("Pasos", string.Join(" | ", p.Propuesta?.Pasos ?? new List<string>()));
        Poner("Fallas", string.Join(" · ", p.Propuesta?.Revision.Fallas.Select(f => f.Concepto) ?? Enumerable.Empty<string>()));
        return r;
    }

    /// <summary>Las demandas de un arreglo de la macro (de cualquier límite): cada elemento, un Array de 8.</summary>
    private static List<DemandaDeZapata> Demandas(object? v)
    {
        var lista = new List<DemandaDeZapata>();

        if (Vba.Simple(v) is not ArregloVba a)
        {
            return lista;
        }

        foreach (var e in a.Datos)
        {
            if (Vba.Simple(e) is not ArregloVba d || d.Dimensiones != 1 || d.Datos.Length < 8)
            {
                continue;
            }

            double N(int i) => Vba.ADouble(d.Datos[i]);
            lista.Add(new DemandaDeZapata(Vba.ACadena(d.Datos[0]), string.Equals(Vba.ACadena(d.Datos[1]).Trim(), "SI", StringComparison.OrdinalIgnoreCase),
                N(2), N(3), N(4), N(5), N(6), N(7)));
        }

        return lista;
    }
}
