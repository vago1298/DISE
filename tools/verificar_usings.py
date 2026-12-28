#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Caza los dos errores de compilacion que este proyecto ha cometido MAS DE UNA VEZ y que
solo aparecen al compilar en Windows, donde estan las bibliotecas de WPF:

  1) CS0103 «El nombre 'X' no existe en el contexto actual»
     Un tipo de WPF usado en un archivo que no importa su espacio de nombres. Paso con
     'Cursors' en MainWindow.Zapatas.cs: el archivo traia System.Windows y
     System.Windows.Media, pero 'Cursors' vive en System.Windows.Input. Los otros
     archivos que lo usan si lo traian, asi que el error solo salia en el nuevo.

  2) CS1976 «No se puede usar un grupo de metodos como argumento de una operacion
     enviada de forma dinamica»
     Pasar el NOMBRE de un metodo -sin invocarlo- a una llamada que se resuelve en
     tiempo de ejecucion porque uno de sus argumentos es 'dynamic'. Paso con
     'new ZapataDrawer(doc, DiametroCmDeVarilla)': 'doc' es dynamic, asi que toda la
     construccion es dinamica, y el enlazador dinamico no puede convertir un grupo de
     metodos a un delegado. Se arregla metiendo el metodo en una variable con su tipo:
     'Func<string?, double> f = DiametroCmDeVarilla;'.

  3) MC3072 «la propiedad 'X' no existe en el espacio de nombres XML ...»
     Una propiedad puesta en una COLUMNA de DataGrid que la columna no tiene. Paso con
     ToolTip="..." en un DataGridTextColumn: una columna de DataGrid no es un control
     -no hereda de FrameworkElement-, asi que no tiene ToolTip. El globo va en el
     elemento de la celda, con ElementStyle. Esto NO lo caza validar.py, que solo
     comprueba que el XAML sea XML bien formado, y en Windows tumba la compilacion.

  4) CS1061 «X no contiene una definicion para Y»
     Un miembro que NO EXISTE pero que se parece a uno que si. Paso con
     'dado.DiamEsqSupEfectivo': lo que existe es 'DiamEsqSup' -el lecho superior es la
     base y no hereda de nadie, asi que no tiene «efectivo»- y 'DiamEsqInfEfectivo'.
     Este es el error mas facil de cometer del proyecto, porque los nombres de los
     modelos son largos y parecidos entre si.

POR QUE ESTO EXISTE
    La aplicacion es WPF y solo compila en Windows. Aqui se comprueba lo que se pueda
    SIN compilador: los usings que hacen falta y los grupos de metodos en llamadas
    dinamicas. No sustituye a compilar, pero estos dos errores ya no vuelven a salir
    despues de una entrega.

    Es deliberadamente una TABLA de tipos conocidos y no un analisis del lenguaje: una
    tabla se entiende, se amplia en una linea y no da falsos positivos raros. Si algun
    dia falta un tipo en la tabla, se agrega cuando se vea el error una vez.

Se usa:
    python3 tools/verificar_usings.py
Devuelve 0 si todo esta bien y 1 si hay algo que corregir.
"""

import os
import re
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
APP = os.path.join(RAIZ, "client", "src", "CadLink.App")

# ----------------------------------------------------------------------
# Los tipos de WPF y de la BCL que se usan en la aplicacion, con su espacio de
# nombres. Solo tipos que se usan como 'Tipo.Miembro' o 'new Tipo(...)': asi no se
# confunde con una PROPIEDAD del mismo nombre -'Cursor', 'Color', 'Background'-, que es
# de donde saldrian los falsos positivos.
# ----------------------------------------------------------------------
TIPOS = {
    "System.Windows": [
        "MessageBox", "MessageBoxButton", "MessageBoxImage", "MessageBoxResult",
        "Application", "Thickness", "GridLength", "Visibility", "TextAlignment",
        "RoutedEventArgs", "SizeChangedEventArgs", "DependencyProperty",
        "FrameworkElement", "DataObject", "Clipboard", "Window",
    ],
    "System.Windows.Input": [
        "Cursors", "Keyboard", "Key", "ModifierKeys", "KeyBinding", "KeyEventArgs",
        "MouseButtonEventArgs", "MouseEventArgs", "ApplicationCommands",
        "CommandBinding", "ExecutedRoutedEventArgs",
    ],
    "System.Windows.Media": [
        "Brushes", "SolidColorBrush", "Colors", "ColorConverter", "FontFamily",
        "RotateTransform", "ScaleTransform", "TranslateTransform", "TransformGroup",
        "VisualTreeHelper", "PathGeometry", "PathFigure", "LineSegment",
        "GeometryGroup", "EllipseGeometry", "RectangleGeometry", "StreamGeometry",
        "DrawingVisual", "FormattedText", "Typeface", "PixelFormats",
        "DoubleCollection",
    ],
    "System.Windows.Shapes": [
        "Ellipse", "Polygon", "Polyline",
    ],
    "System.Windows.Controls": [
        "TextBox", "ComboBox", "CheckBox", "DataGrid", "TextBlock", "Border",
        "StackPanel", "ScrollViewer", "MenuItem", "TabItem",
        "SelectionChangedEventArgs", "TextChangedEventArgs", "Orientation",
        "DataGridCell", "DataGridRow", "DataGridColumn",

        # LOS ARGUMENTOS DE LOS EVENTOS DEL DataGrid. Faltaban, y por faltar dejaron
        # pasar hasta Windows un CS0246: el manejador de CellEditEnding de la hoja de
        # placas base declaraba 'DataGridCellEditEndingEventArgs e' y el archivo no
        # importa System.Windows.Controls.
        #
        # El patron que los caza -'Tipo nombre)'- ya estaba; lo que faltaba era el
        # nombre en esta tabla. Van los seis del DataGrid de una vez, porque el que se
        # deje fuera es el que va a salir la proxima vez.
        "DataGridCellEditEndingEventArgs", "DataGridRowEditEndingEventArgs",
        "DataGridBeginningEditEventArgs", "DataGridPreparingCellForEditEventArgs",
        "DataGridSortingEventArgs", "InitializingNewItemEventArgs",
    ],
    "System.Windows.Threading": [
        "DispatcherTimer", "DispatcherPriority",
    ],
    "System.Windows.Media.Imaging": [
        "BitmapImage", "PngBitmapEncoder", "RenderTargetBitmap", "BitmapFrame",
    ],
    "System.Collections.ObjectModel": [
        "ObservableCollection", "ReadOnlyObservableCollection",
    ],
    "System.ComponentModel": [
        "PropertyChangedEventArgs", "PropertyChangedEventHandler", "CancelEventArgs",
    ],
    "System.Globalization": [
        "CultureInfo", "NumberStyles",
    ],
    "System.Text": [
        "StringBuilder", "Encoding",
    ],
    "System.Text.Json": [
        "JsonSerializer", "JsonSerializerOptions",
    ],
    "System.Diagnostics": [
        "Process", "Stopwatch", "Debug",
    ],
    "System.Runtime.InteropServices": [
        "Marshal",
    ],
}

# Espacios de nombres que el proyecto trae SOLOS, sin escribirlos en cada archivo:
# los implicitos del SDK mas los que el .csproj agrega con <Using Include="..." />.
# Si se toca esa lista en el .csproj, hay que tocar esta.
GLOBALES = {
    "System", "System.Collections.Generic", "System.IO", "System.Linq",
    "System.Net.Http", "System.Threading", "System.Threading.Tasks",
}

# ----------------------------------------------------------------------
# Utilidades
# ----------------------------------------------------------------------


def sin_comentarios_ni_textos(codigo):
    """El codigo sin comentarios ni literales, para no leer un tipo dentro de un texto."""
    codigo = re.sub(r"/\*.*?\*/", " ", codigo, flags=re.S)
    codigo = re.sub(r"//[^\n]*", " ", codigo)

    #  LOS LITERALES DE CARACTER, ANTES QUE LAS CADENAS. Y no es un adorno: un '"' -la
    #  comilla doble como caracter, que este proyecto usa para escribir pulgadas- deja una
    #  comilla suelta para el regex de las cadenas, que entonces empareja DESDE ahi hasta
    #  la siguiente comilla del archivo y se come el codigo que haya en medio.
    #
    #  Pasaba de verdad: en TrazoZapata.cs se comia veintinueve lineas, entre ellas la
    #  declaracion de TramosCm, y las comprobaciones de este archivo daban por no
    #  declarado un metodo que si estaba. Un verificador que se come el codigo que tiene
    #  que revisar dice «todo correcto» sin haberlo mirado.
    codigo = re.sub(r"'(?:\\.|[^'\\])'", "' '", codigo)

    #  LAS CADENAS, LAS DOS CLASES EN UNA SOLA PASADA. Separadas -primero las verbatim y
    #  despues las normales- la primera pasada encuentra el @" que hay DENTRO de la cadena
    #  ".Replace("@", ...)" y se lleva por delante todo hasta la comilla siguiente. Otras
    #  veintinueve lineas comidas, y las mismas consecuencias.
    #
    #  Con la alternativa en un solo regex, el recorrido va de izquierda a derecha y cada
    #  comilla se interpreta una sola vez: la de una cadena normal cierra su cadena y ya no
    #  puede volver a abrir nada.
    #
    #  Y la cadena normal NO cruza renglon -[^"\\\n]-, porque en C# no puede: asi una
    #  comilla desemparejada se queda en su linea en lugar de comerse el archivo.
    codigo = re.sub(r'@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"', '""', codigo, flags=re.S)

    return codigo


def espacios_importados(codigo):
    """Los espacios de nombres que el archivo importa, mas los globales del proyecto."""
    nombres = set(GLOBALES)

    for m in re.finditer(r"^\s*using\s+(?:static\s+)?([A-Za-z_][\w.]*)\s*;", codigo, re.M):
        nombres.add(m.group(1))

    # 'using Alias = System.IO.Path;' NO importa un espacio: importa un tipo. Se anota
    # aparte porque el alias basta para que el nombre exista.
    alias = set(
        m.group(1)
        for m in re.finditer(r"^\s*using\s+(\w+)\s*=\s*[\w.]+\s*;", codigo, re.M)
    )

    # El propio espacio del archivo: 'namespace CadLink.App;'
    m = re.search(r"^\s*namespace\s+([A-Za-z_][\w.]*)\s*;", codigo, re.M)

    if m:
        nombres.add(m.group(1))

    return nombres, alias


# ----------------------------------------------------------------------
# Lo que SI acepta una columna de DataGrid. Una columna no es un control: no tiene
# ToolTip, ni Margin, ni Padding, ni IsEnabled, ni Style. Lo que se le pone de mas no
# falla en tiempo de ejecucion: falla al COMPILAR, con MC3072.
# ----------------------------------------------------------------------
COLUMNA_COMUN = {
    "Header", "HeaderStyle", "HeaderStringFormat", "HeaderTemplate",
    "HeaderTemplateSelector", "Width", "MinWidth", "MaxWidth", "CanUserSort",
    "CanUserResize", "CanUserReorder", "DisplayIndex", "IsReadOnly", "SortMemberPath",
    "SortDirection", "Visibility", "CellStyle", "ClipboardContentBinding",
    "DragIndicatorStyle", "Foreground", "Background", "FontFamily", "FontSize",
    "FontStyle", "FontWeight", "x:Name", "x:Uid",
}

COLUMNA_PROPIA = {
    "DataGridTextColumn": {"Binding", "ElementStyle", "EditingElementStyle"},
    "DataGridCheckBoxColumn": {
        "Binding", "ElementStyle", "EditingElementStyle", "IsThreeState"},
    "DataGridHyperlinkColumn": {
        "Binding", "ElementStyle", "EditingElementStyle", "ContentBinding", "TargetName"},
    "DataGridComboBoxColumn": {
        "ElementStyle", "EditingElementStyle", "ItemsSource", "SelectedItemBinding",
        "SelectedValueBinding", "SelectedValuePath", "DisplayMemberPath", "TextBinding"},
    "DataGridTemplateColumn": {
        "CellTemplate", "CellTemplateSelector", "CellEditingTemplate",
        "CellEditingTemplateSelector"},
}

fallos = []
comprobaciones = 0


def revisar_usings(ruta, codigo):
    """Cada tipo de la tabla que se use en el archivo tiene que tener su using."""
    global comprobaciones

    limpio = sin_comentarios_ni_textos(codigo)
    espacios, alias = espacios_importados(codigo)

    for espacio, tipos in TIPOS.items():
        for tipo in tipos:
            # Uso como miembro estatico -'Cursors.Wait'- o como constructor -'new Ellipse'.
            # El (?<![\w.]) es lo que evita el falso positivo de 'mt.Color' o '_miTextBox'.
            usado = re.search(
                r"(?<![\w.])" + tipo + r"\s*\.\s*\w"
                r"|new\s+" + tipo + r"\s*[({]"
                r"|<\s*" + tipo + r"\s*[,>]"

                # EL TIPO GENERICO, ESCRITO EN UNA DECLARACION.
                # Esto FALTABA, y por faltar dejo pasar un error de compilacion hasta
                # Windows: 'public static ObservableCollection<string> X { get; } = new();'
                # no es 'Tipo.Miembro' ni 'new Tipo(...)' -el 'new()' no repite el tipo- ni
                # el tipo DENTRO de otro generico, asi que ninguno de los tres patrones de
                # arriba lo veia. Es justo como se declara una lista observable, o sea el
                # caso mas corriente que hay.
                r"|(?<![\w.])" + tipo + r"\s*<"

                # Y el tipo a secas en una declaracion: 'StringBuilder sb = new();',
                # 'CultureInfo? c;', 'Process p, q;'. Mismo motivo.
                r"|(?<![\w.])" + tipo + r"\??\s+\w+\s*(?:=|;|\)|,)",
                limpio,
            )

            if not usado:
                continue

            comprobaciones += 1

            if espacio in espacios or tipo in alias:
                continue

            # Puede estar escrito con su nombre completo en el propio uso.
            if re.search(re.escape(espacio) + r"\s*\.\s*" + tipo, limpio):
                continue

            linea = limpio[: usado.start()].count("\n") + 1

            fallos.append(
                f"{os.path.basename(ruta)}({linea}): usa '{tipo}' y no importa "
                f"'{espacio}'. Es el CS0103 de siempre: agrega "
                f"'using {espacio};' al principio del archivo."
            )


def revisar_grupos_de_metodos(ruta, codigo):
    """Ningun nombre de metodo suelto en una llamada que lleve un 'dynamic'."""
    global comprobaciones

    limpio = sin_comentarios_ni_textos(codigo)

    # Los metodos declarados en el archivo: son los candidatos a colarse como nombre
    # suelto. Un identificador cualquiera no basta como pista; el nombre de un metodo si.
    metodos = set(
        m.group(1)
        for m in re.finditer(
            r"(?:public|private|protected|internal)\s+(?:static\s+)?"
            r"(?:async\s+)?[\w<>,?\[\]\s.]+?\s+(\w+)\s*\(",
            limpio,
        )
    )

    # Las variables declaradas 'dynamic': 'dynamic doc = ...'.
    dinamicas = set(
        m.group(1) for m in re.finditer(r"\bdynamic\s+(\w+)\s*=", limpio)
    )

    if not dinamicas or not metodos:
        return

    for m in re.finditer(r"(?:new\s+\w+|\.\s*\w+|\b\w+)\s*\(([^()\n]*)\)", limpio):
        args = [a.strip() for a in m.group(1).split(",") if a.strip()]

        if not any(a in dinamicas for a in args):
            continue

        comprobaciones += 1

        for a in args:
            if a in metodos:
                linea = limpio[: m.start()].count("\n") + 1

                fallos.append(
                    f"{os.path.basename(ruta)}({linea}): pasa el metodo '{a}' a una "
                    "llamada que lleva un 'dynamic', asi que se resuelve en tiempo de "
                    "ejecucion y da CS1976. Metelo antes en una variable con su tipo: "
                    f"'Func<...> f = {a};' y pasa 'f'."
                )


def revisar_columnas_de_datagrid(ruta, xaml):
    """Ninguna columna de DataGrid con una propiedad que las columnas no tienen."""
    global comprobaciones

    for m in re.finditer(r"<(DataGrid\w*Column)\b((?:[^>\"]|\"[^\"]*\")*?)/?>", xaml, re.S):
        tipo = m.group(1)

        if tipo not in COLUMNA_PROPIA:
            continue

        validas = COLUMNA_COMUN | COLUMNA_PROPIA[tipo]

        for atr in re.finditer(r'([\w:.]+)\s*=\s*"', m.group(2)):
            nombre = atr.group(1)

            # 'DataGridTextColumn.ElementStyle' y demas propiedades escritas con su
            # tipo delante son validas: se comprueba la parte de despues del punto.
            corto = nombre.split(".")[-1] if "." in nombre and ":" not in nombre else nombre

            comprobaciones += 1

            if corto in validas or nombre in validas:
                continue

            linea = xaml[: m.start()].count("\n") + 1

            fallos.append(
                f"{os.path.basename(ruta)}({linea}): {tipo} lleva '{nombre}', y una "
                "columna de DataGrid no tiene esa propiedad: no es un control. Es el "
                "MC3072. Si es un globo o un margen, va en el elemento de la celda, "
                "con ElementStyle o CellStyle."
            )


# ----------------------------------------------------------------------
# Miembros de la BCL, de WPF y de la interop de AutoCAD que se usan por su nombre y NO
# estan declarados en el proyecto. No hace falta que este la lista entera: solo los que
# se parecen a algo nuestro, que son los que darian un falso positivo.
# ----------------------------------------------------------------------
AJENOS = {
    # De la Revit API: UIApplication.MainWindowHandle, el dueno de los cuadros de los botones.
    # Se parece a la MainWindow de la aplicacion, pero no es un error de nombre.
    "MainWindowHandle",
    # De WPF y de la API de AutoCAD (TextBlock.HorizontalAlignmentProperty, la posicion del
    # texto de las cotas) y de la Revit API (BooleanOperationsType.Intersect). Se parecen a
    # Horizontal, HorizontalesConGancho e Interseccion de CadLink.Diseno, pero son de fuera.
    "HorizontalTextPosition", "HorizontalAlignmentProperty", "Intersect",
    # El espacio de nombres System.Windows.Controls.Primitives de WPF (ToggleButton, Popup), que
    # se escribe completo en ComandoCorte.cs. Se parece a Primitiva y Primitivas de la escena del
    # diagrama de interaccion (CadLink.Diseno.Graficos), pero es de WPF.
    "Primitives",
    "BackgroundScaleFactor", "UseBackgroundColor", "BackgroundColor", "BackgroundFill",
    "AttachmentPoint", "InsertionPoint", "ParagraphAlignment", "TextAlignmentPoint",
    "HorizontalAlignment", "VerticalAlignment", "VerticalContentAlignment",
    "EntityTransparency", "ConstantWidth", "PatternScale", "HatchStyle", "StyleName",
    "TextInsideAlign", "TextOutsideAlign", "ForceLineInside", "TextMovement",
    "TextRotation", "TextPosition", "TextOverride", "TextInside", "ActiveDimStyle",
    "GetBoundingBox", "AppendOuterLoop", "AddLightWeightPolyline", "AddDimAligned",
    "InsertBlock", "SetVariable", "GetVariable", "ZoomExtents", "ActiveDocument",
    "ModelSpace", "TextStyles", "DimStyles", "Linetypes", "Layers", "Blocks",
    "SelectedItem", "SelectedIndex", "SelectedItems", "SelectedDate", "SelectedValue",
    "ItemsSource", "IsDropDownOpen", "IsExpanded", "IsChecked", "IsEnabled",
    "InvokeMember", "GetProperties", "GetIndexParameters", "PropertyType",
    "ToUpperInvariant", "ToLowerInvariant", "InvariantCulture", "CurrentCulture",
    "OrdinalIgnoreCase", "StringComparison", "NumberStyles", "PropertyChanged",
    "PropertyName", "ContainsKey", "TryGetValue", "FirstOrDefault", "ElementAt",
    "SetDatabaseDefaults", "TrueColor", "ObjectName", "StartPoint", "EndPoint",
    # De la COTA de AutoCAD, por objeto. ExtensionLineExtend se parece a «Extension» de
    # este proyecto y se reportaba como CS1061 sin serlo: es una propiedad de AcadDimension
    # y el objeto es dynamic.
    #
    # ExtensionLineOffset es su hermana -DIMEXO- y llego con el detalle de la placa base:
    # se reportaba igual, por parecerse a «Extension» y a «ExtensionDeLoDibujado».
    "ExtensionLineExtend", "ExtensionLineOffset", "ExtLineFixedLenSuppress",
    "DecimalSeparator", "ArrowheadSize", "TextHeight",
    "LinetypeScale", "AddSolid", "MoveToTop", "GetExtensionDictionary",
    "AddMText", "AddText", "AddHatch", "AddCircle", "AddLine", "AddArc", "Evaluate",
    "SetFont", "CopyFrom", "Regen", "Update", "Delete", "Move", "Rotate", "Explode",
    "ScreenUpdating", "ShowDialog", "InitializeComponent", "Children", "Content",
    "MessageBoxButton", "MessageBoxImage", "MessageBoxResult", "RoutedEventArgs",
    "NewItems", "OldItems", "SelectionChanged", "SizeChanged", "ActualWidth",
    "ActualHeight", "StrokeThickness", "StrokeDashArray", "SolidColorBrush",
    "FontFamily", "FontWeight", "FontStyle", "TextAlignment", "TextWrapping",
    "HasFeature", "SetLeft", "SetTop", "SetZIndex", "GetTempPath", "GetFileName",
    "GetFileNameWithoutExtension", "GetDirectoryName", "GetFullPath", "WriteAllText",
    "ReadAllText", "WriteAllBytes", "ReadAllBytes", "AppendAllText", "CreateDirectory",
    "SerializeToUtf8Bytes", "Deserialize", "Serialize", "PropertyNamingPolicy",
    "WriteIndented", "DefaultIgnoreCondition", "AllowTrailingCommas",
    "PropertyChangedEventArgs", "PropertyChangedEventHandler", "CancelEventArgs",
    "NotifyCollectionChangedEventArgs", "DataGridCellEditEndingEventArgs",
}


def _prefijo_comun(a, b):
    n = 0
    for x, y in zip(a, b):
        if x != y:
            break
        n += 1
    return n


def revisar_miembros_que_no_existen(rutas):
    """
    Un miembro que no existe en el proyecto pero se parece MUCHO a uno que si.

    Solo se avisa cuando el nombre comparte al menos 8 caracteres de principio con un
    miembro declarado. Con menos, un miembro de la BCL o de la interop de AutoCAD que
    no este en la lista de arriba daria un aviso falso, y un verificador que avisa de
    lo que esta bien se deja de leer.
    """
    global comprobaciones

    declarados = set()
    textos = {}

    for ruta in rutas:
        with open(ruta, encoding="utf-8") as fh:
            t = sin_comentarios_ni_textos(fh.read())

        # Fuera los 'using' y el 'namespace': ahi los puntos separan ESPACIOS DE NOMBRES
        # -System.Diagnostics, CadLink.Licensing- y no miembros de nada.
        t = re.sub(r"^\s*(?:global\s+)?using[^\n;]*;", " ", t, flags=re.M)
        t = re.sub(r"^\s*namespace[^\n;{]*[;{]", " ", t, flags=re.M)

        textos[ruta] = t

        for m in re.finditer(
            r"\b(?:public|private|protected|internal)\s+"
            r"(?:static\s+|readonly\s+|const\s+|virtual\s+|override\s+|sealed\s+|"
            r"abstract\s+|partial\s+|new\s+|required\s+|async\s+)*"
            r"[\w<>,?\[\]\.\(\) ]+?\s+(\w+)\s*(?:=>|=|;|\{|\()",
            t,
        ):
            declarados.add(m.group(1))

        # Nombres de las columnas del XAML y demas identificadores de la clase.
        for m in re.finditer(r"\b_(\w+)\b", t):
            declarados.add("_" + m.group(1))

        # Los miembros de un ENUM no llevan modificador de acceso, asi que el patron de
        # arriba no los ve: 'ClasePlanta.Diagonal' es un miembro de enum, no un error.
        for m in re.finditer(r"\benum\s+\w+[^{]*\{([^}]*)\}", t, re.S):
            for id_ in re.findall(r"[A-Za-z_]\w*", m.group(1)):
                declarados.add(id_)

        # Los parametros POSICIONALES de un record tampoco llevan modificador, y sin
        # embargo son propiedades publicas: 'Parrilla(double[] Circulos)' declara
        # .Circulos. Sin esto, el dia que aparecio 'CirculosDelMuro' el verificador
        # senalo el .Circulos de la parrilla como si no existiera, que es justo el
        # aviso falso que hace que un verificador se deje de leer.
        for m in re.finditer(r"\brecord\s+(?:struct\s+|class\s+)?\w+\s*\(([^)]*)\)", t):
            for parte in m.group(1).split(","):
                # Con valor por omisión -'bool Amplios = true'- el nombre es lo que va antes del
                # '='. Sin esto se tomaba 'true' como nombre declarado y el parámetro quedaba
                # «sin declarar»: falso positivo en CadLink.Diseno.
                ids = re.findall(r"[A-Za-z_]\w*", parte.split("=")[0])
                if ids:
                    declarados.add(ids[-1])

    largos = [d for d in declarados if len(d) >= 8]

    for ruta, t in textos.items():
        for m in re.finditer(r"\.\s*([A-Z][A-Za-z0-9]{7,})\b(?!\s*\()", t):
            nombre = m.group(1)

            if nombre in declarados or nombre in AJENOS:
                continue

            comprobaciones += 1

            parecidos = [
                d for d in largos
                if d != nombre and _prefijo_comun(d, nombre) >= 8
            ]

            if not parecidos:
                continue

            linea = t[: m.start()].count("\n") + 1

            fallos.append(
                f"{os.path.basename(ruta)}({linea}): '{nombre}' no esta declarado en el "
                f"proyecto y se parece a {', '.join(sorted(parecidos)[:3])}. Es el "
                "CS1061: revisa el nombre del miembro."
            )


# ----------------------------------------------------------------------
#  4-bis. EL MIEMBRO EXISTE, PERO NO EN ESA CLASE  (CS0117)
# ----------------------------------------------------------------------
#  ═══════════════════════════════════════════════════════════════════════════════════
#  'Branding.ProductName' ROMPIO LA COMPILACION Y ESTA HERRAMIENTA NO LO VIO.
#
#  El motivo es que la comprobacion 4 pregunta si el NOMBRE esta declarado en alguna
#  parte del proyecto, y 'ProductName' lo esta: es de AppInfo. Lo que no preguntaba es
#  si esta declarado en LA CLASE por la que se le pide, y ahi estaba el error:
#
#      MessageBox.Show(..., Branding.ProductName, ...);
#      // error CS0117: 'Branding' no contiene una definicion para 'ProductName'
#
#  Branding solo carga el logo. El titulo del producto es de AppInfo, y las dos son
#  clases estaticas del propio proyecto, asi que el nombre correcto esta a un punto de
#  distancia y la equivocacion es facil.
#
#  ESTO SOLO SE MIRA EN LAS CLASES ESTATICAS del cliente, y a proposito: una clase
#  estatica no hereda de nada, asi que todo lo que se le pueda pedir tiene que estar
#  escrito en su cuerpo. En una clase normal, 'X.Miembro' puede venir de una clase base
#  -Row, Window, UserControl- y mirar solo su cuerpo daria avisos falsos.
#  ═══════════════════════════════════════════════════════════════════════════════════

#  Las estaticas que se declaran en los .cs del cliente, con su cuerpo ya unido si son
#  parciales. El cuerpo se recorta contando llaves: un regex no sabe cerrar bloques.
RE_ESTATICA = re.compile(
    r"\b(?:public|internal)\s+static\s+(?:partial\s+)?class\s+(\w+)")


def _cuerpo_desde(texto, desde):
    """El cuerpo entre llaves que arranca en 'desde', contando anidamiento."""
    abre = texto.find("{", desde)

    if abre < 0:
        return ""

    nivel = 0

    for i in range(abre, len(texto)):
        if texto[i] == "{":
            nivel += 1
        elif texto[i] == "}":
            nivel -= 1

            if nivel == 0:
                return texto[abre + 1:i]

    return texto[abre + 1:]


def _miembros_de(cuerpo):
    """Todo lo que se le puede pedir a la clase por su nombre."""
    miembros = set()

    # Propiedades, campos, metodos y constantes, con o sin modificador de acceso.
    #  El tipo de retorno puede OCUPAR VARIOS RENGLONES -una tupla de tuplas no cabe en
    #  uno-, asi que en esa parte se admiten espacios en blanco de cualquier clase, saltos
    #  incluidos. No puede cruzar una sentencia: ni ';' ni '{' ni '}' estan admitidos.
    for m in re.finditer(
        r"\b(?:public|private|protected|internal)\s+"
        r"(?:(?:static|readonly|const|virtual|override|sealed|abstract|partial|new|"
        r"required|async|extern|unsafe)\s+)*"
        r"[\w<>,?\[\]\.\(\)\s]+?\s+(\w+)\s*(?:=>|=|;|\{|\()",
        cuerpo,
    ):
        miembros.add(m.group(1))

    # Los tipos anidados TAMBIEN se piden con el punto: SimbolosSoldadura.TextoDwg.
    for m in re.finditer(
        r"\b(?:public|internal|private)\s+(?:static\s+|sealed\s+|readonly\s+|partial\s+)*"
        r"(?:class|record|record\s+struct|struct|enum|interface)\s+(\w+)",
        cuerpo,
    ):
        miembros.add(m.group(1))

    return miembros


def revisar_miembros_de_estaticas(rutas):
    """Cada 'Estatica.Miembro' se busca en el cuerpo de ESA clase estatica."""
    global comprobaciones

    cuerpos = {}
    textos = {}

    for ruta in rutas:
        with open(ruta, encoding="utf-8") as fh:
            t = sin_comentarios_ni_textos(fh.read())

        t = re.sub(r"^\s*(?:global\s+)?using[^\n;]*;", " ", t, flags=re.M)
        textos[ruta] = t

        for m in RE_ESTATICA.finditer(t):
            cuerpos.setdefault(m.group(1), "")
            cuerpos[m.group(1)] += "\n" + _cuerpo_desde(t, m.end())

    miembros = {c: _miembros_de(cuerpo) for c, cuerpo in cuerpos.items()}

    # Los nombres que cada proyecto declara como propiedad, campo o parametro de record. Un
    # 'x.Varilla.Nombre' -precedido de un punto- es la propiedad Varilla de x si el proyecto la
    # declara, no la estatica Varilla de otro proyecto.
    def _proyecto(r):
        partes = os.path.normpath(r).split(os.sep)
        return partes[partes.index("src") + 1] if "src" in partes and partes.index("src") + 1 < len(partes) else ""

    declarados_por_proyecto = {}
    for ruta_p, t_p in textos.items():
        nombres = declarados_por_proyecto.setdefault(_proyecto(ruta_p), set())
        nombres.update(re.findall(r"\b[A-Z]\w*\??\s+([A-Z]\w*)\s*(?:[,)=]|\{\s*get)", t_p))

    for ruta, t in textos.items():
        # Un miembro del archivo que se llama igual que una estatica de otro proyecto -la
        # propiedad 'VarillaCorrugada Varilla' de un record de CadLink.Diseno frente a la clase
        # estatica 'Varilla' de la aplicacion- TAPA a la clase dentro de su tipo: C# busca un
        # nombre simple primero entre los miembros. Ahi 'Varilla.Nombre' es la propiedad, no la
        # estatica, y revisarlo contra la estatica daria un CS0117 falso.
        tapadas = {
            n for n in miembros
            if re.search(r"\b(?!" + n + r"\b)[A-Z]\w*\??\s+" + n + r"\s*(?:[,)]|\{\s*get)", t)
        }

        for m in re.finditer(r"\b([A-Z]\w+)\s*\.\s*([A-Za-z_]\w*)\b", t):
            clase, miembro = m.group(1), m.group(2)

            if clase not in miembros or clase in tapadas:
                continue

            antes = t[:m.start()].rstrip()
            if antes.endswith(".") and clase in declarados_por_proyecto.get(_proyecto(ruta), set()):
                continue

            comprobaciones += 1

            if miembro in miembros[clase]:
                continue

            linea = t[: m.start()].count("\n") + 1
            donde = [c for c, ms in miembros.items() if miembro in ms and c != clase]

            pista = (f" Ese miembro es de {', '.join(sorted(donde)[:2])}."
                     if donde else "")

            fallos.append(
                f"{os.path.basename(ruta)}({linea}): '{clase}' no tiene "
                f"'{miembro}'.{pista} Es el CS0117."
            )


# ----------------------------------------------------------------------
#  5. NINGUN PARAMETRO ES 'dynamic'
# ----------------------------------------------------------------------
#  ═══════════════════════════════════════════════════════════════════════════════════
#  UN ARGUMENTO 'dynamic' VUELVE DINAMICA LA LLAMADA ENTERA.
#
#  Y con ella el RESULTADO: un metodo que declara devolver
#  '(double X0, double Y0, double X1, double Y1)?' pasa a devolver dynamic en cuanto se
#  le pasa un dynamic, asi que deconstruirlo no compila -CS8133, "no se pueden
#  deconstruir los objetos dinamicos"- y asignarlo a un tipo concreto se resuelve en
#  tiempo de ejecucion.
#
#  Paso de verdad en SolapasDrawer: 'AreaImprimible(dynamic lay)' y 'Caja(dynamic ent)'
#  reventaron la compilacion con once errores. Lo peor es que ninguna de estas
#  herramientas lo vio venir, y por eso existe esta comprobacion.
#
#  LA REGLA: el 'dynamic' se queda DENTRO del metodo, donde de verdad hace falta para
#  hablar con COM. Las fronteras van tipadas: el parametro es 'object' y adentro se
#  hace 'dynamic x = parametro;'. Es lo que ya hacian los otros dibujantes.
#
#  Se permite en el CONSTRUCTOR, que es donde entra el documento de AutoCAD, y en los
#  campos: ahi no hay ninguna llamada cuyo resultado se pueda contaminar.
#  ═══════════════════════════════════════════════════════════════════════════════════

#  LA COMPROBACION ES ESTRECHA A PROPOSITO: solo los que devuelven una TUPLA.
#
#  Con un parametro dynamic, un metodo que devuelve 'string' o 'bool' sigue compilando
#  -la conversion se resuelve en tiempo de ejecucion-, asi que marcarlos seria ruido: en
#  este proyecto hay seis asi y todos funcionan. El que NO compila es el que devuelve una
#  tupla, porque a una tupla se le hace 'var (a, b) = ...' y eso es exactamente el CS8133.
#  Y es el caso que rompio la compilacion tres veces en el mismo archivo.

RE_TUPLA_CON_DYNAMIC = re.compile(
    r"^[ \t]*(?:public|private|protected|internal)"
    r"(?:[ \t]+(?:static|async|override|virtual|sealed|new|unsafe|extern))*"
    r"[ \t]+\([^()]*\)\??[ \t]+(\w+)[ \t]*\(([^()]*)\)", re.M)


def revisar_parametros_dynamic(ruta, codigo):
    limpio = sin_comentarios_ni_textos(codigo)

    for m in RE_TUPLA_CON_DYNAMIC.finditer(limpio):
        metodo, params = m.group(1), m.group(2)

        if not re.search(r"\bdynamic\b", params):
            continue

        linea = limpio[: m.start()].count("\n") + 1

        fallos.append(
            f"{os.path.basename(ruta)}({linea}): '{metodo}' devuelve una TUPLA y "
            "recibe un parametro 'dynamic'. Un argumento dynamic vuelve dinamica la "
            "llamada entera, asi que el resultado deja de ser la tupla declarada y "
            "deconstruirlo no compila (CS8133: no se pueden deconstruir los objetos "
            "dinamicos). Declara el parametro como 'object' y haz "
            "'dynamic x = parametro;' dentro del metodo.")


# ----------------------------------------------------------------------
#  6. LO QUE SE INTENTO AQUI Y NO SE PUDO
# ----------------------------------------------------------------------
#  ═══════════════════════════════════════════════════════════════════════════════════
#  UN MIEMBRO QUE FALTA NO SE PUEDE CAZAR EN GENERAL SIN UN COMPILADOR.
#
#  La comprobacion 4 solo caza TYPOS -pide ocho caracteres de principio comun con un
#  miembro que si existe- y eso deja pasar el caso contrario: un miembro que no se parece
#  a nada porque simplemente NO ESTA. Paso de verdad: editando SolapasDrawer con un
#  recorte de texto me lleve por delante catorce metodos y ninguna herramienta dijo nada.
#  El balance de llaves seguia bien y los usings tambien.
#
#  Intente cazarlo aqui, y no salio. Se apunta lo aprendido para que nadie lo repita:
#
#    - Por 'var x = new Tipo(...)' el tipo se conoce, pero enumerar sus miembros exige
#      parsear el archivo. Los RECORDS declaran los suyos en la lista posicional del
#      encabezado, que puede llevar tipos tupla -'(double X, double Y) A'- y contar
#      parentesis a mano da avisos falsos: ocho seguidos en PanoDeLosa.
#    - Descartando los records quedan las CLASES PARCIALES, repartidas en varios
#      archivos, y atribuir cada miembro a su clase sin analisis de ambitos vuelve a
#      fallar: otros ocho, en cuatro dibujantes que compilan perfectamente.
#    - Y el mismo nombre de variable -'lado', 'dibujante'- es de tipos distintos en
#      metodos distintos del mismo archivo.
#
#  Un verificador que avisa de lo que esta bien se deja de leer, asi que la comprobacion
#  general se retiro. La version ESTRECHA -solo el par SolapasDrawer / MainWindow.Solapas,
#  donde los dos archivos se conocen- vive en tools/verificar_solapas.py y si caza el
#  defecto. Lo mismo se puede hacer para otro par el dia que haga falta.
#  ═══════════════════════════════════════════════════════════════════════════════════


def main():
    if not os.path.isdir(APP):
        print(f"No encuentro {APP}")
        return 1

    archivos = sorted(
        os.path.join(dir_, f)
        for dir_, _, fs in os.walk(APP)
        for f in fs
        if f.endswith(".cs") and "obj" not in dir_ and "bin" not in dir_
    )

    print("=" * 78)
    print(" USINGS Y LLAMADAS DINAMICAS DE LA APLICACION WPF")
    print("=" * 78)
    print()

    for ruta in archivos:
        with open(ruta, encoding="utf-8") as fh:
            codigo = fh.read()

        revisar_usings(ruta, codigo)
        revisar_grupos_de_metodos(ruta, codigo)

    # Los miembros se revisan contra TODO el cliente: los modelos y la biblioteca de
    # AutoCAD estan en otras carpetas y son justo donde viven los nombres largos.
    cliente = sorted(
        os.path.join(dir_, f)
        for dir_, _, fs in os.walk(os.path.join(RAIZ, "client", "src"))
        for f in fs
        if f.endswith(".cs") and "obj" not in dir_ and "bin" not in dir_
    )

    revisar_miembros_que_no_existen(cliente)

    # Y el CS0117: el miembro existe, pero no en la clase por la que se le pide.
    revisar_miembros_de_estaticas(cliente)

    # LOS PARAMETROS 'dynamic' SE REVISAN EN TODO EL CLIENTE, no solo en la aplicacion
    # WPF. El defecto que motivo esta comprobacion estaba en CadLink.Cad -SolapasDrawer-,
    # que es justo donde vive el 'dynamic' porque es quien habla con COM. Revisando solo
    # CadLink.App, esta comprobacion decia "todo correcto" sin haber mirado el archivo
    # roto: un verde falso, que es peor que no tener la comprobacion.
    for ruta in cliente:
        with open(ruta, encoding="utf-8") as fh:
            revisar_parametros_dynamic(ruta, fh.read())

    xamls = sorted(
        os.path.join(dir_, f)
        for dir_, _, fs in os.walk(APP)
        for f in fs
        if f.endswith(".xaml") and "obj" not in dir_ and "bin" not in dir_
    )

    for ruta in xamls:
        with open(ruta, encoding="utf-8") as fh:
            revisar_columnas_de_datagrid(ruta, fh.read())

    print(f" {len(archivos)} archivo(s) de codigo y {len(xamls)} de XAML revisados, "
          f"{comprobaciones} uso(s) comprobados.")
    print()

    if fallos:
        print("=" * 78)
        print(f" HAY {len(fallos)} COSA(S) QUE NO VAN A COMPILAR:")
        print("=" * 78)

        for f in fallos:
            print("  - " + f)

        return 1

    print("=" * 78)
    print(" Todo correcto: cada tipo tiene su using, ninguna llamada dinamica recibe")
    print(" un nombre de metodo suelto, ninguna columna de DataGrid lleva una")
    print(" propiedad que no tiene y ningun parametro es 'dynamic'.")
    print("=" * 78)

    return 0


if __name__ == "__main__":
    sys.exit(main())
