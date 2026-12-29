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

    public override bool Tiene(string miembro) => string.Equals(miembro, "ProponerZapataAislada", StringComparison.OrdinalIgnoreCase);

    public override object? Leer(string miembro, ArgsVba args)
    {
        if (!Tiene(miembro))
        {
            throw NoAdmite(miembro);
        }

        return ProponerZapataAislada(args);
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
