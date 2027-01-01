using CadLink.Etabs;
using CadLink.Memorias.Salida;
using CadLink.Memorias.Vista3D;
using Sap = SAP2000v1;

// ============================================================================
//  2.1.2 DE LA MEMORIA CON SAP2000 (RONDA 26)
//
//  «Agregar vistas del modelo» lee tambien los patrones de carga, los casos y las combinaciones (CadLink.Etabs/CargasCsi.cs) y los
//  pasa a la memoria (Vista3D/CargasDelModelo.De, como lo hace la App), con el SAP2000 de prueba (Sap2000Falso/Cargas.cs): sus tipos
//  con los nombres de ETABS, los factores, y SAP2000 con sus unidades de siempre. (Con ETABS: tools/prueba-fuerzas-etabs.)
// ============================================================================

internal static class PruebaCargas26
{
    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        Console.WriteLine("[cargas 2.1.2] los estados de carga y las combinaciones de SAP2000 para la memoria");
        PruebaModos.ModeloEnSap2000(Sap.eUnits.kip_in_F);
        Sap.SimuladorSapDeCargas.Reiniciar();
        Sap.SimuladorSapDeCargas.Patrones.AddRange(new[] { ("DEAD", Sap.eLoadPatternType.Dead, 1.0), ("SCM", Sap.eLoadPatternType.SuperDead, 0.0), ("LIVE", Sap.eLoadPatternType.Live, 0.0) });
        Sap.SimuladorSapDeCargas.Combinaciones["1.3CM+1.5CV"] = (0, new List<(Sap.eCNameType, string, double)> { (Sap.eCNameType.LoadCase, "DEAD", 1.3), (Sap.eCNameType.LoadCase, "SCM", 1.3), (Sap.eCNameType.LoadCase, "LIVE", 1.5) });
        Sap.SimuladorSapDeCargas.Combinaciones["ENVOLVENTE"] = (1, new List<(Sap.eCNameType, string, double)> { (Sap.eCNameType.LoadCombo, "1.3CM+1.5CV", 1) });
        Sap.ModeloSapDeAcero.Combinaciones.Clear();
        Sap.ModeloSapDeAcero.Combinaciones.AddRange(new[] { "1.3CM+1.5CV", "ENVOLVENTE" });

        try
        {
            using var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Sap2000 };
            cx.Conectar();
            var l = CargasCsi.Leer(cx);

            // Como la App (MainWindow.VistasDelModelo.cs).
            var c = CargasDelModelo.De(cx.NombreDelDestino, cx.Modelo, "2025-01-01 00:00",
                l.Patrones.Select(x => (x.Nombre, x.Tipo, x.PesoPropio)), l.Casos.Select(x => (x.Nombre, x.Tipo, x.SubTipo)),
                l.Combinaciones.Select(x => (x.Nombre, x.Tipo, x.Terminos.Select(t => (t.Nombre, t.Factor)))));
            Check("SAP2000: los patrones con su tipo y su peso propio (Dead 1, Superimposed Dead 0, Live 0)",
                string.Join(" | ", c.Patrones.Select(p => $"{p.Nombre} {p.Tipo} {p.PesoPropio}")) == "DEAD Dead 1 | SCM Superimposed Dead 0 | LIVE Live 0",
                string.Join(" | ", c.Patrones.Select(p => $"{p.Nombre} {p.Tipo} {p.PesoPropio}")));
            Check("SAP2000: los casos con el tipo de las tablas (Linear Static, Modal - Eigen)",
                c.Casos.Count == PruebaModos.Casos.Length && c.Casos.All(x => x.Tipo is "Linear Static" or "Modal - Eigen") && c.Casos.Any(x => x.Tipo == "Modal - Eigen"),
                string.Join(" | ", c.Casos.Select(x => x.Nombre + " " + x.Tipo)));
            Check("SAP2000: las combinaciones con sus términos y factores (Linear Add y Envelope)",
                c.Combinaciones.Count == 2 && c.Combinaciones[0].Tipo == "Linear Add" && c.Combinaciones[0].Terminos.Select(t => t.Factor).SequenceEqual(new[] { 1.3, 1.3, 1.5 })
                && c.Combinaciones[1].Tipo == "Envelope" && c.Combinaciones[1].Terminos.Single().Nombre == "1.3CM+1.5CV" && l.Avisos.Count == 0, string.Join(" | ", l.Avisos));
            var tablas = EstadosDeCargaEnLaMemoria.Tablas(c);
            Check("y en 2.1.2: la tabla de combinaciones de la memoria modelo (Name, Load Name; 4 renglones: 3 términos y la envolvente)",
                tablas.Count == 1 && tablas[0].Filas.Count == 4 && tablas[0].Filas[3].SequenceEqual(new[] { "ENVOLVENTE", "1.3CM+1.5CV" }));
        }
        catch (EtabsException ex)
        {
            Check("SAP2000 de prueba: conectar", false, ex.Message);
        }

        Check("SAP2000 vuelve a sus unidades (kip-in)", Sap.SimuladorSap.Unidades == Sap.eUnits.kip_in_F, Sap.SimuladorSap.Unidades.ToString());
        Sap.SimuladorSapDeCargas.Reiniciar();
        Sap.ModeloSapDeAcero.Combinaciones.Clear();
        Sap.SimuladorSap.Reiniciar();
    }
}
