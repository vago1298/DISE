"""
Comprueba el INSTALADOR: lo que no se puede probar sin Windows, pero si se puede leer.

Aqui no hay Windows ni Inno Setup, asi que no se puede compilar el paquete. Lo que si se
puede es vigilar las cosas que, si se rompen, no se descubren hasta que el instalador ya
esta en la computadora de un cliente:

  1. QUE LA LLAVE PRIVADA NO SE EMPAQUETE. Firma las licencias. Si se cuela en el
     instalador, cualquier cliente puede emitirse licencias validas y el cobro deja de
     servir. No se arregla con un parche: hay que generar otro par de llaves, y eso
     invalida a TODOS los clientes que ya instalaron.

  2. QUE LA VERSION NO SE DESDOBLE. La version vive en el .csproj. Si el guion del
     instalador trae otra escrita a mano, el cliente acaba con un «CadLink 1.0.0» en
     Agregar o quitar programas que en realidad es otra cosa, y el servidor de licencias
     registra una version que no es la que corre.

  3. QUE NO SE PISE LO QUE EL CLIENTE EDITO. La configuracion y los dos catalogos crecen
     en la maquina del cliente. Copiarlos encima en cada actualizacion le borra el trabajo
     sin avisar.

  4. QUE EL AppId SIGA SIENDO EL MISMO. Es con lo que Windows sabe que la version nueva es
     la misma aplicacion. Cambiarlo deja dos CadLink instalados a la vez.

  5. QUE NO SE REPARTA APUNTANDO A localhost. El localhost del cliente es su maquina: no
     podria activar nunca.

  6. LO DE PRODISIS. Desde la ronda 15 el usuario pidio a proposito que CadLink traiga
     los datos de peligro de PRODISIS 4 (INEEL/CFE) para probar: van dentro de
     CadLink.Memorias (Sismo/prodisis-peligro.bin). Eso no falla, pero se AVISA en grande:
     ese paquete no es para clientes. Lo que sigue fallando: mallas sueltas (.bix,
     .bix.raw, .enc), la carpeta de un lector de fuera y los textos de su descifrado.
"""

import os
import re
import struct
import sys

fallos = []


def check(nombre, ok, detalle=""):
    if ok:
        print(f"  OK    {nombre}")
    else:
        print(f"  FALLA {nombre}" + (f" -> {detalle}" if detalle else ""))
        fallos.append(nombre)


RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")


def leer(*partes):
    ruta = os.path.join(RAIZ, *partes)

    if not os.path.exists(ruta):
        return ""

    with open(ruta, encoding="utf-8", errors="replace") as f:
        return f.read()


def prosa(t):
    """
    El texto con los saltos de renglon y las marcas de comentario aplanados.

    Hace falta porque tanto el guion de Inno como el contrato parten las frases en varios
    renglones -y el guion las parte ademas con la barra de continuacion-. Buscar la frase
    tal cual fallaba por un salto de linea, que es un falso positivo de los que hacen
    desconfiar de las comprobaciones.
    """
    return re.sub(r"[\s;\\]+", " ", t)


ISS = leer("installer", "CadLink.iss")
BAT = leer("6-crear-instalador.bat")
CSPROJ = leer("client", "src", "CadLink.App", "CadLink.App.csproj")
EULA = leer("installer", "LICENCIA.txt")
DOC = leer("docs", "distribucion.md")
IGNORE = leer(".gitignore")

print()
print("=" * 78)
print("EL PAQUETE EXISTE Y SE ARMA CON UN SOLO COMANDO")
print("=" * 78)

check("hay guion de instalador", bool(ISS))
check("y un solo comando que lo arma", bool(BAT))

#  AUTOCONTENIDO: es lo que hace que el cliente no tenga que instalar .NET. Sin esto, el
#  instalador pesa poco y no arranca en ninguna maquina que no sea la del que lo hizo.
check("la aplicacion se publica autocontenida, sin exigirle .NET al cliente",
      "--self-contained true" in BAT
      and "-r win-x64" in BAT
      and "<PublishSingleFile>true</PublishSingleFile>" in CSPROJ)

#  LA CARPETA SE BORRA ANTES DE PUBLICAR: si quedan archivos de una version anterior, el
#  comodin del guion se los lleva al cliente.
check("se publica en limpio, sin restos de la version anterior",
      'if exist "%PUBLICADO%" rd /s /q "%PUBLICADO%"' in BAT)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  Y SE BORRA obj Y bin, QUE ES LO DEL ICONO.
#
#  El icono va incrustado en el .exe como recurso de Windows. Si MSBuild considera que
#  el ensamblado ya esta al dia -porque el codigo no cambio, solo el .ico-, no lo vuelve
#  a compilar y el ejecutable sale con el icono ANTERIOR. El sintoma es de los que
#  desesperan: se cambia el icono, se vuelve a publicar, y el acceso directo sigue igual.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("y se borra lo compilado, o el .exe se queda con el icono anterior",
      'if exist "%CARPETA_APP%\\obj" rd /s /q "%CARPETA_APP%\\obj"' in BAT
      and 'if exist "%CARPETA_APP%\\bin" rd /s /q "%CARPETA_APP%\\bin"' in BAT
      and "sale con el icono ANTERIOR" in BAT)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  LA MISMA CARPETA EN LOS DOS ARCHIVOS.
#
#  El .bat publica en una ruta y el guion empaqueta de otra. Si una cambia y la otra no,
#  el instalador se arma con lo que quedo de la vez anterior -o no se arma-, y el error
#  no dice que las rutas no coinciden.
#  ═══════════════════════════════════════════════════════════════════════════════════
m_pub_iss = re.search(r'#define\s+Publicado\s+"\.\.\\([^"]+)"', ISS)
m_carpeta = re.search(r'set "CARPETA_APP=%RAIZ%([^"]+)"', BAT)
m_pub_bat = re.search(r'set "PUBLICADO=%CARPETA_APP%\\([^"]+)"', BAT)

ruta_iss = m_pub_iss.group(1) if m_pub_iss else None
ruta_bat = (m_carpeta.group(1) + "\\" + m_pub_bat.group(1)
            if m_carpeta and m_pub_bat else None)

check("el .bat publica en la misma carpeta de la que empaqueta el guion",
      ruta_iss is not None and ruta_iss == ruta_bat,
      f"guion={ruta_iss}  bat={ruta_bat}")

print()
print("=" * 78)
print("LA LLAVE PRIVADA NO SALE DE AQUI")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  ESTE ES EL CHEQUEO IMPORTANTE DE TODO EL ARCHIVO.
#
#  Un instalador con la llave privada dentro no es un error que se parchee: hay que
#  generar otro par de llaves, y como la publica va embebida en los ejecutables ya
#  repartidos, eso invalida a todos los clientes instalados.
#  ═══════════════════════════════════════════════════════════════════════════════════
m_ex = re.search(r"Excludes:\s*\"([^\"]+)\"", ISS)
excluidos = m_ex.group(1).lower() if m_ex else ""

check("el guion excluye las llaves privadas",
      "*.pem" in excluidos and "*.key" in excluidos,
      f"Excludes = {excluidos!r}")

check("y la base de licencias, que trae los datos de los clientes",
      "*.db" in excluidos and "*.sqlite" in excluidos)

#  LOS SIMBOLOS facilitan desarmar el programa y ademas pesan. Se siguen generando, para
#  poder leer un informe de error, pero se quedan en la maquina de quien compila.
check("y los simbolos de depuracion", "*.pdb" in excluidos)

#  NI UNA MENCION a la carpeta de llaves ni al servidor: el instalador es de la APP.
check("el guion no mira la carpeta de llaves ni la del servidor",
      "server\\keys" not in ISS.lower()
      and "private" not in ISS.lower()
      and re.search(r'Source:\s*"[^"]*server', ISS) is None)

#  Y EL REPOSITORIO NO SE LLEVA LOS INSTALADORES ARMADOS: pesan unos 80 MB cada uno y
#  GitHub rechaza los de mas de 100.
check("los instaladores armados no se suben al repositorio",
      re.search(r"^dist/\s*$", IGNORE, re.M) is not None)

print()
print("=" * 78)
print("LA VERSION SALE DE UN SOLO SITIO")
print("=" * 78)

m_ver = re.search(r"<Version>([\d.]+)</Version>", CSPROJ)
version = m_ver.group(1) if m_ver else ""

check("el .csproj declara la version", bool(version), version)

#  EL .bat LA LEE DEL .csproj y se la pasa al guion. Escribirla en dos sitios es como se
#  acaba repartiendo un «1.0.0» que en realidad es otra cosa.
check("el .bat la lee del .csproj, no la trae escrita",
      'for /f "tokens=3 delims=<>" %%v in (\'findstr /c:"<Version>"' in BAT
      and "/DVersion=%VER%" in BAT)

#  Y EL VALOR POR OMISION DEL GUION COINCIDE, para el caso de compilarlo a mano.
m_def = re.search(r'#define\s+Version\s+"([\d.]+)"', ISS)
check("y el valor por omision del guion coincide con el .csproj",
      m_def is not None and m_def.group(1) == version,
      f"guion = {m_def.group(1) if m_def else None}, csproj = {version}")

check("el nombre del archivo lleva la version",
      "OutputBaseFilename={#Nombre}-Setup-{#Version}" in ISS)

print()
print("=" * 78)
print("LO QUE EL CLIENTE EDITO NO SE PISA")
print("=" * 78)

#  La configuracion lleva la direccion del servidor y la ruta de SU logo; los catalogos
#  crecen con los perfiles y los aceros que el agrega.
ISS_PLANO = prosa(ISS)

for archivo in ("cadlink.config.json", "perfiles-acero.csv", "aceros.csv"):
    #  Del  Source:  de este archivo hasta el siguiente: ahi viven sus Flags.
    i = ISS_PLANO.find(archivo + '"')
    j = ISS_PLANO.find("Source:", i + 1)
    regla = ISS_PLANO[i:j if j > i else len(ISS_PLANO)] if i >= 0 else ""

    check(f"{archivo} solo se copia si no existe",
          "onlyifdoesntexist" in regla, regla.strip()[:90])

    #  Y ADEMAS FUERA DEL COMODIN, o se copiaria dos veces y la segunda pisaria.
    check(f"y {archivo} esta excluido del comodin",
          archivo.lower() in excluidos)

#  LA LICENCIA ACTIVADA SE QUEDA: reinstalar no debe obligar a reactivar ni gastar otra
#  activacion en el servidor.
check("el guion dice por que no se borra la licencia al desinstalar",
      "license.dat" in ISS and "Liberar este equipo" in ISS_PLANO)

print()
print("=" * 78)
print("EL PAQUETE SE INSTALA SIN PEDIR CONTRASENA")
print("=" * 78)

#  En un despacho el ingeniero casi nunca es administrador de su maquina. Un instalador que
#  pide contrasena se queda sin instalar hasta que pase el de sistemas.
check("no exige ser administrador",
      "PrivilegesRequired=lowest" in ISS)

check("pero el que lo sea puede instalarlo para todo el equipo",
      "PrivilegesRequiredOverridesAllowed=dialog" in ISS)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  EL AppId NO SE CAMBIA NUNCA MAS. Es con lo que Windows reconoce que la version nueva
#  es la MISMA aplicacion y la actualiza encima. Cambiarlo deja dos CadLink instalados,
#  dos accesos directos y dos entradas en Agregar o quitar programas.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("el AppId esta fijo y no es el de ejemplo de Inno",
      "AppId={{7B2C9E14-4A6D-4F58-9C31-2E8D5A0B7F63}" in ISS
      and "AppId={{XXXX" not in ISS)

check("el guion avisa de que el AppId no se cambia",
      "NO SE CAMBIA NUNCA MAS" in ISS)

check("se pide cerrar la app en lugar de obligar a reiniciar",
      "CloseApplications=yes" in ISS)

#  .NET 8 no corre en Windows 8.1 ni antes. Mas vale decirlo en el instalador, que lo
#  explica, que dejar que la app no arranque sin motivo aparente.
check("se declara el Windows minimo", "MinVersion=10.0" in ISS)

#  EL ICONO ES OPCIONAL: hoy no hay app.ico en el repositorio, y el guion tiene que
#  compilar igual en lugar de reventar por un archivo que falta.
check("el icono es opcional y no rompe la compilacion",
      "#if FileExists(" in ISS and "#ifdef HayIcono" in ISS)

print()
print("=" * 78)
print("NO SE REPARTE UN PAQUETE ROTO")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  LOS TRES FRENOS DEL .bat. Cada uno corresponde a una forma de repartir un instalador
#  que no puede funcionar en casa del cliente.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("se detiene si la configuracion apunta a localhost",
      ":config_localhost" in BAT
      and 'findstr /c:"servidorLicencias" "%CFG%" | findstr /c:"localhost"' in BAT)

check("y si el servidor de licencias no usa https",
      ":config_sin_tls" in BAT
      and 'findstr /c:"servidorLicencias" "%CFG%" | findstr /c:"https://"' in BAT)

check("y si falta la llave publica embebida",
      'findstr /c:"PEGA_AQUI_TU_LLAVE_PUBLICA"' in BAT and ":falta_llave" in BAT)

#  PERO SE PUEDE PROBAR EN CASA: si los frenos no tuvieran salida, no habria manera de
#  probar la instalacion sin montar el servidor publico primero.
check("pero se puede armar un paquete de prueba a proposito",
      'if /i "%~1"=="prueba"' in BAT
      and BAT.count("if defined PRUEBA goto :config_ok") == 2)

check("y el paquete de prueba se anuncia como tal",
      "MODO PRUEBA" in BAT)

print()
print("=" * 78)
print("EL ICONO DEL EJECUTABLE")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  EL ICONO DEL ACCESO DIRECTO SALE DEL .exe, NO DEL INSTALADOR.
#
#  Sin  Assets\app.ico  el .csproj no pone ningun icono, el .exe se queda con el
#  generico de Windows, y el acceso directo del escritorio hereda ese generico. No hay
#  nada que se pueda arreglar en el instalador: el icono se incrusta al compilar.
#
#  Y UN .ico NO ES UNA IMAGEN, SON VARIAS: Windows toma 16 px para la barra de tareas,
#  32 para el escritorio, 48 para iconos medianos y 256 para la vista grande. Con una
#  sola medida, el sistema la reduce al vuelo y a 16 px queda una manchita.
#
#  Un .ico mal armado no da un icono feo: ROMPE LA COMPILACION. Por eso aqui se abre y
#  se revisa entrada por entrada.
#  ═══════════════════════════════════════════════════════════════════════════════════
RUTA_ICONO = os.path.join(RAIZ, "client", "src", "CadLink.App", "Assets", "app.ico")

check("hay icono para el ejecutable", os.path.exists(RUTA_ICONO))

ICO = b""

if os.path.exists(RUTA_ICONO):
    with open(RUTA_ICONO, "rb") as f:
        ICO = f.read()

entradas = []
problemas = []

if len(ICO) > 6:
    reservado, tipo, cuantas = struct.unpack("<HHH", ICO[:6])

    check("el encabezado dice que es un icono, no un cursor",
          reservado == 0 and tipo == 1, f"reservado={reservado} tipo={tipo}")

    for i in range(cuantas):
        crudo = ICO[6 + 16 * i:6 + 16 * i + 16]

        if len(crudo) < 16:
            problemas.append("directorio truncado")
            break

        w, h, colores, rsv, planos, bits, tam, desde = struct.unpack("<BBBBHHII", crudo)
        w = w or 256
        h = h or 256
        datos = ICO[desde:desde + tam]

        entradas.append(w)

        if len(datos) != tam:
            problemas.append(f"{w}px: la imagen se sale del archivo")
            continue

        if datos[:8] == b"\x89PNG\r\n\x1a\n":
            continue

        #  ENTRADA BMP: el encabezado declara el DOBLE de alto -imagen mas mascara de
        #  1 bit- y el tamano tiene que cuadrar al byte. Si no cuadra, Windows lee la
        #  mascara como pixeles y el icono sale negro o cortado.
        cabeza, bw, bh, bplanos, bbits = struct.unpack("<IiiHH", datos[:16])
        esperado = 40 + w * h * 4 + ((w + 31) // 32) * 4 * h

        if cabeza != 40 or bw != w or bh != 2 * h or bbits != 32:
            problemas.append(f"{w}px: encabezado {cabeza}/{bw}x{bh}/{bbits} bits")
        elif len(datos) != esperado:
            problemas.append(f"{w}px: {len(datos)} bytes, se esperaban {esperado}")

check("todas las entradas estan bien formadas",
      not problemas, "; ".join(problemas))

#  LAS CUATRO MEDIDAS QUE WINDOWS PIDE DE VERDAD.
faltantes = [m for m in (16, 32, 48, 256) if m not in entradas]

check("trae las medidas que Windows usa: 16, 32, 48 y 256",
      not faltantes, f"faltan {faltantes} - hay {sorted(entradas)}")

#  LA DE 256 COMPRIMIDA: sin comprimir son 256 KB de una sola entrada.
if 256 in entradas:
    i = entradas.index(256)
    _, _, _, _, _, _, tam256, desde256 = struct.unpack(
        "<BBBBHHII", ICO[6 + 16 * i:6 + 16 * i + 16])

    check("la de 256 va comprimida en PNG",
          ICO[desde256:desde256 + 8] == b"\x89PNG\r\n\x1a\n" and tam256 < 100_000,
          f"{tam256:,} bytes")

#  EL COMPILADOR LO INCRUSTA. La condicion Exists() esta para que el proyecto compile
#  aunque el icono no este, en lugar de fallar con un error que no dice nada.
check("el compilador lo incrusta en el .exe",
      "<ApplicationIcon Condition=\"Exists('Assets\\app.ico')\">Assets\\app.ico"
      "</ApplicationIcon>" in CSPROJ)

#  Y EL INSTALADOR USA EL MISMO, para que el propio setup.exe no salga generico.
check("y el instalador se pone el mismo icono",
      '#define RutaIcono "..\\client\\src\\CadLink.App\\Assets\\app.ico"' in ISS
      and "SetupIconFile={#RutaIcono}" in ISS)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  PARA PONER EL ICONO PROPIO NO HAY QUE EDITAR NADA: se copia el .ico a la carpeta
#  installer y el .bat lo toma con el nombre que tenga. Pedirle a alguien que renombre
#  un archivo a  app.ico  y lo meta cuatro carpetas adentro es pedirle que se
#  equivoque.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("el .bat toma el icono que uno deje en la carpeta installer",
      'for %%i in ("%RAIZ%installer\\*.ico")' in BAT
      and 'copy /y "%ICONOTUYO%" "%ICONOAPP%"' in BAT)

check("o junto a los propios .bat, que es donde uno lo suelta",
      'for %%i in ("%RAIZ%*.ico")' in BAT)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  Y SI NO, LA RUTA QUE YA ESTA EN LA CONFIGURACION.
#
#  Es la unica de las tres que SOBREVIVE A VOLVER A DESCARGAR EL ZIP, porque viaja
#  dentro del proyecto. Un archivo copiado a mano en installer se pierde en cuanto se
#  extrae una version nueva.
#
#  El .bat lo saca con cuatro sustituciones de cmd, que no se pueden ejecutar aqui. Lo
#  que si se puede es repetirlas en Python sobre la MISMA configuracion y comprobar que
#  el resultado es una ruta a un .ico: asi, si algun dia se cambia el formato del
#  archivo -o se le quita el espacio despues de los dos puntos- esto falla en lugar de
#  fallar callando en la maquina del usuario.
#  ═══════════════════════════════════════════════════════════════════════════════════
#  LA CLAVE ES «icono», NO «logo». Se pidio el perfil I como icono, y el .bat leia el logo
#  -el CADLINK.ico de la empresa-: el ejecutable salia con el logo de CadLink. El logo es la
#  marca de la pantalla de inicio; el icono, otra cosa.
check("y si no, la ruta de la clave icono de la configuracion -no la del logo-",
      'findstr /c:"icono" "%CFGFUENTE%" ^| findstr /v /c:"//"' in BAT
      and 'findstr /c:"logo" "%CFGFUENTE%"' not in BAT
      and "set \"LINEA=%LINEA:*: =%\"" in BAT
      and 'set "ICONOTUYO=%ICONOTUYO:/=\\%"' in BAT)

CONFIG = leer("client", "src", "CadLink.App", "cadlink.config.json")


def icono_de_la_config(texto):
    """Las mismas cuatro sustituciones que hace el .bat, en Python."""
    #  findstr /c:"icono"  |  findstr /v /c:"//"      -distingue mayusculas-
    lineas = [l for l in texto.splitlines() if "icono" in l and "//" not in l]

    if not lineas:
        return None

    linea = lineas[0]
    corte = linea.find(": ")            # %LINEA:*: =%

    if corte < 0:
        return None

    linea = linea[corte + 2:].replace(",", "")   # %LINEA:,=%

    return linea.strip('"').replace("/", "\\")   # el for /f y %...:/=\%


RUTA_CFG = icono_de_la_config(CONFIG)

check("el filtro de comentarios deja un solo renglon, no un ejemplo del bloque de ayuda",
      len([l for l in CONFIG.splitlines() if "icono" in l and "//" not in l]) == 1,
      f"{[l.strip()[:40] for l in CONFIG.splitlines() if 'icono' in l and '//' not in l]}")

check("y de ese renglon sale VACIO -el perfil I del repositorio- o una ruta a un .ico",
      RUTA_CFG is not None and '"' not in RUTA_CFG
      and (RUTA_CFG == "" or (RUTA_CFG.lower().endswith(".ico") and "\\" in RUTA_CFG)),
      f"{RUTA_CFG}")

check("y viene vacio: sin tocar nada, el icono es el perfil I",
      RUTA_CFG == "" and '"icono": "",' in CONFIG)

#  UN .png EN ESA CLAVE ES VALIDO PARA EL LOGO Y NO PARA EL ICONO, y eso se explica en
#  lugar de dejar al usuario pensando que su logo no se aplico.
check("un .png en esa clave se rechaza explicando la diferencia",
      ":icono_no_es_ico" in BAT and "Para el icono del ejecutable hace falta un .ico de verdad." in BAT)

check("y una ruta que ya no existe tambien se avisa",
      ":icono_no_esta" in BAT and "no encuentro el icono que dice" in BAT)

check("y avisa si no hay ninguno, en lugar de repartir el generico callando",
      ":sin_icono" in BAT and "icono" in BAT and "generico de Windows" in BAT)

#  SE INFORMA EL TAMANO DEL .ico QUE SE VA A INCRUSTAR. Es lo unico que permite saber,
#  sin instalar nada, si el ejecutable se hizo con el icono nuevo o con el de antes.
check("se informa el tamano y la fecha del icono que se incrusta",
      'for %%a in ("%ICONOAPP%") do echo    %%~za bytes, del %%~ta' in BAT)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  EL ICONO DEL RAYO SE RECHAZA, NO SE AVISA.
#
#  El rayo era el icono de las primeras versiones -de cuando se creyo que el programa
#  hablaba con ETAP, que es de instalaciones electricas- y el usuario pidio no volver a
#  verlo. Un .ico viejo puede seguir dando vueltas en installer, en la raiz, o en una
#  copia del proyecto que no se volvio a descargar, y en ese caso GANA sobre el del
#  repositorio.
#
#  Un aviso mas entre veinte renglones de compilacion no se lee. Se para.
#  ═══════════════════════════════════════════════════════════════════════════════════
DIAG = leer("verificar-icono.bat")

m_rayo_bat = re.search(r'set "TAMANO_DEL_RAYO=(\d+)"', BAT)
m_rayo_diag = re.search(r'set "TAMANO_DEL_RAYO=(\d+)"', DIAG)
m_perfil = re.search(r'set "TAMANO_DEL_PERFIL=(\d+)"', DIAG)

check("el .bat se niega a armar el paquete con el icono del rayo",
      m_rayo_bat is not None
      and 'if "%TAMICONO%"=="%TAMANO_DEL_RAYO%" goto :icono_es_el_rayo' in BAT
      and ":icono_es_el_rayo" in BAT
      and "ESE ICONO ES EL DEL RAYO" in BAT)

check("y explica de donde pudo salir, que es lo que hay que borrar",
      "borra ese .ico de ahi" in BAT
      and "descomprimelo en una carpeta NUEVA" in BAT)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  Y LOS DOS TAMANOS TIENEN QUE CUADRAR CON LA REALIDAD.
#
#  Son constantes escritas a mano en dos .bat. Si algun dia se regenera el icono y
#  cambia de tamano, la constante se queda vieja y el reconocimiento deja de servir sin
#  que nada lo diga. Aqui se compara contra el archivo de verdad.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("los dos .bat reconocen el rayo por el mismo tamano",
      m_rayo_bat and m_rayo_diag and m_rayo_bat.group(1) == m_rayo_diag.group(1),
      f"instalador={m_rayo_bat.group(1) if m_rayo_bat else None} "
      f"diagnostico={m_rayo_diag.group(1) if m_rayo_diag else None}")

check("el repositorio NO trae el icono del rayo",
      m_rayo_bat is not None and len(ICO) != int(m_rayo_bat.group(1)),
      f"app.ico mide {len(ICO)}")

check("y el tamano con el que se reconoce el perfil I es el del archivo de verdad",
      m_perfil is not None and int(m_perfil.group(1)) == len(ICO),
      f"constante={m_perfil.group(1) if m_perfil else None}  archivo={len(ICO)}")

print()
print("=" * 78)
print("EL DIAGNOSTICO DE 'SIGO VIENDO EL ICONO VIEJO'")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  UN .bat QUE SE ABRE CON DOBLE CLIC Y DICE QUE ESTA PASANDO.
#
#  Las causas de seguir viendo el icono anterior son cuatro, y ninguna se ve: un .ico
#  viejo en installer que manda sobre el del proyecto, una carpeta del proyecto de una
#  version anterior, una compilacion sin borrar, o la cache de iconos del Explorador.
#  Preguntarle al usuario "que dice el reporte" no funciono; un archivo que se abre con
#  doble clic y se queda en pantalla, si.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("hay un diagnostico que se abre con doble clic", bool(DIAG))

check("mira los cuatro sitios de donde puede salir el icono",
      'for %%i in ("%RAIZ%installer\\*.ico")' in DIAG
      and 'for %%i in ("%RAIZ%*.ico")' in DIAG
      and 'findstr /c:"icono" "%CFGFUENTE%"' in DIAG
      and "%ICONOAPP%" in DIAG)

check("dice el tamano de cada uno, que es como se distinguen",
      "%%~zi bytes" in DIAG and "%%~za bytes" in DIAG)

#  LAS OTRAS DOS CAUSAS, que no son iconos.
check("revisa tambien la compilacion vieja y lo ya instalado",
      "%CARPETA_APP%\\obj" in DIAG
      and "%LOCALAPPDATA%\\Programs\\CadLink\\CadLink.exe" in DIAG)

#  EL TRUCO QUE CIERRA EL CASO: el instalador recien armado lleva el mismo icono y es un
#  archivo nuevo, asi que la cache del Explorador no lo tiene guardado. Si ese se ve bien
#  y el del escritorio no, lo que se esta viendo es la cache.
check("y ensena como distinguir la cache de Windows de un icono mal armado",
      "MIRA EL ICONO DEL PROPIO INSTALADOR" in DIAG
      and "cierra sesion" in DIAG)

check("no cambia nada, solo informa",
      "Esto no cambia nada" in DIAG
      and "del /" not in DIAG
      and "rd /s" not in DIAG
      and "copy " not in DIAG)

check("y se queda en pantalla",
      DIAG.rstrip().endswith("exit /b 0") and "pause" in DIAG)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  Y EL INSTALADOR REFRESCA LA CACHE DE ICONOS.
#
#  El Explorador guarda los iconos que ya dibujo y los reutiliza mientras la ruta del
#  ejecutable no cambie. Al actualizar con un icono nuevo, el acceso directo puede
#  seguir ensenando el anterior durante dias, y el usuario no tiene forma de saber que
#  lo que ve es una imagen guardada y no su programa.
#  ═══════════════════════════════════════════════════════════════════════════════════
check("el instalador refresca la cache de iconos de Windows",
      'Filename: "{sys}\\ie4uinit.exe"; Parameters: "-show"' in ISS
      and "runhidden skipifdoesntexist" in ISS)

#  EL DIBUJO DEL MARCADOR DE POSICION NO SE REPITE: se importa del que ya existia. Con
#  el poligono escrito en dos archivos, el icono y el logo acabarian distintos.
GEN = leer("tools", "make_icon.py")

check("el icono de muestra se genera del mismo dibujo que el logo",
      "from make_placeholder_logo import" in GEN
      and "PERFIL_I" in GEN
      and "MEDIDAS = (16, 24, 32, 48, 64, 128, 256)" in GEN)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  LA MARCA ES LA SECCION DE UN PERFIL I, Y ESO TRAE DOS PROPIEDADES QUE SE PUEDEN
#  COMPROBAR EN NUMEROS.
#
#  La primera version llevaba un rayo -de cuando se creyo que el programa hablaba con
#  ETAP, que es de instalaciones electricas- y ademas de no decir nada en un programa de
#  estructuras, tenia diagonales: al reducirlo a 16 px salian dientes de sierra.
#  ═══════════════════════════════════════════════════════════════════════════════════
sys.path.insert(0, os.path.join(RAIZ, "tools"))

try:
    from make_placeholder_logo import PERFIL_I, SIZE  # noqa: E402
except ImportError as fallo:  # pragma: no cover
    PERFIL_I, SIZE = [], 512
    check("se puede leer el dibujo de la marca", False, str(fallo))

#  TODAS LAS ARISTAS A ESCUADRA: cada par de vertices seguidos comparte la x o la y. Es
#  lo que evita los dientes de sierra al reducir, y lo que un rayo no puede cumplir.
diagonales = [
    (PERFIL_I[i], PERFIL_I[(i + 1) % len(PERFIL_I)])
    for i in range(len(PERFIL_I))
    if PERFIL_I[i][0] != PERFIL_I[(i + 1) % len(PERFIL_I)][0]
    and PERFIL_I[i][1] != PERFIL_I[(i + 1) % len(PERFIL_I)][1]
]

check("la marca no tiene ni una diagonal, asi que no se dientea al reducir",
      PERFIL_I and not diagonales, f"{diagonales}")

check("y es un perfil I de doce vertices", len(PERFIL_I) == 12, f"{len(PERFIL_I)}")

#  CENTRADA. Descentrada media unidad no se nota en el 256 y en el de 16 px se ve.
xs = [p[0] for p in PERFIL_I] or [0]
ys = [p[1] for p in PERFIL_I] or [0]

check("esta centrada en el lienzo",
      (min(xs) + max(xs)) == SIZE and (min(ys) + max(ys)) == SIZE,
      f"x {min(xs)}..{max(xs)}  y {min(ys)}..{max(ys)}")

#  MAS ALTA QUE ANCHA, como un IR de verdad. Cuadrada se leeria como la letra I.
check("tiene la proporcion de un IR: mas peralte que ancho",
      (max(ys) - min(ys)) > (max(xs) - min(xs)),
      f"{max(xs) - min(xs)} x {max(ys) - min(ys)}")

#  ═══════════════════════════════════════════════════════════════════════════════════
#  Y EL DETALLE MAS FINO TIENE QUE SOBREVIVIR A 16 PIXELES.
#
#  Es el tamano al que Windows dibuja el icono en la barra de tareas. Un patin de menos
#  de pixel y medio se convierte en un gris translucido y el perfil deja de leerse: se
#  ve una manchita azul. Por eso los patines son gruesos aunque en un perfil real sean
#  mas delgados.
#  ═══════════════════════════════════════════════════════════════════════════════════
if len(PERFIL_I) == 12:
    patin = PERFIL_I[2][1] - PERFIL_I[1][1]      # del alto del patin superior
    alma = PERFIL_I[3][0] - PERFIL_I[10][0]      # del ancho del alma
    fino = min(patin, alma)

    check("el detalle mas fino aguanta 16 px",
          fino / SIZE * 16 >= 1.5,
          f"{fino} de {SIZE} = {fino / SIZE * 16:.2f} px a 16")

print()
print("=" * 78)
print("LO QUE LEE WINDOWS: ASCII PURO Y CRLF")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  ESTO YA PASO, Y COSTO UN DIA.
#
#  El .bat se abria y se cerraba en menos de un segundo, sin mensaje, sin llegar a
#  ningun pause. El contenido estaba bien; lo que estaba mal eran los BYTES:
#
#    1. Tres caracteres no ASCII en unos comentarios. cmd.exe con  chcp 65001  lee el
#       archivo por POSICION DE BYTE y decodifica UTF-8: cuando la cuenta de bytes y la
#       de caracteres dejan de coincidir, un  goto  reanuda la lectura en el sitio
#       equivocado y el archivo termina de golpe. Los otros seis .bat del proyecto
#       tienen CERO bytes no ASCII, y no era casualidad.
#
#    2. Finales de renglon LF en lugar de CRLF, por lo mismo.
#
#  No se puede probar aqui -no hay cmd.exe-, asi que se comprueba lo unico que se
#  puede comprobar: los bytes.
#  ═══════════════════════════════════════════════════════════════════════════════════
DE_WINDOWS = sorted(
    f for f in os.listdir(RAIZ) if f.lower().endswith(".bat")
) + [os.path.join("installer", "CadLink.iss"), os.path.join("installer", "LICENCIA.txt")]

check("se encontraron los archivos que consume Windows",
      len(DE_WINDOWS) >= 9, f"{len(DE_WINDOWS)}: {DE_WINDOWS}")

con_acentos = []
con_lf = []

for nombre in DE_WINDOWS:
    with open(os.path.join(RAIZ, nombre), "rb") as f:
        crudo = f.read()

    if any(b > 126 for b in crudo):
        con_acentos.append(nombre)

    #  Un LF que no venga precedido de CR. Basta uno para descolocar la lectura.
    if crudo.replace(b"\r\n", b"").count(b"\n"):
        con_lf.append(nombre)

check("ninguno lleva un solo byte fuera de ASCII",
      not con_acentos, f"{con_acentos}")

check("y todos terminan los renglones con CRLF",
      not con_lf, f"{con_lf}")

#  Y QUE NO SE DESHAGA AL ENTREGARLO. Sin esto, git convierte los finales de renglon
#  segun quien clone y por donde: el zip de GitHub -que es por donde llegan de verdad-
#  no siempre aplica la conversion.
check("git no toca los finales de renglon de esos archivos",
      re.search(r"^\*\.bat\s+-text\s*$", leer(".gitattributes"), re.M) is not None
      and re.search(r"^\*\.iss\s+-text\s*$", leer(".gitattributes"), re.M) is not None)

check("y se explica por que, para que nadie lo 'arregle'",
      "POSICION DE BYTE" in leer(".gitattributes"))

print()
print("=" * 78)
print("SE PUEDE USAR CON DOBLE CLIC")
print("=" * 78)

#  AL DAR DOBLE CLIC EN UN .bat NO HAY FORMA DE PASARLE PARAMETROS. Pedir el modo por
#  parametro era pedir algo que el usuario no puede dar: se pregunta.
check("el modo se pregunta, no se exige por parametro",
      'set /p "OPCION=' in BAT
      and ":modo_elegido" in BAT
      and 'if "%OPCION%"=="1" set "PRUEBA=1"' in BAT)

check("pero desde la consola tambien se acepta el parametro",
      'if /i "%~1"=="prueba" set "PRUEBA=1"' in BAT)

#  Y SI SE ESCRIBE CUALQUIER OTRA COSA, se avisa y se para con pause: no se arma a
#  ciegas el paquete que no era.
check("una respuesta que no sea 1 ni 2 se rechaza",
      "No entendi" in BAT)

#  TODA SALIDA DE ERROR PASA POR pause. Si no, la ventana se cierra y el usuario no
#  alcanza a leer que fue lo que fallo, que es justo el problema que trajo todo esto.
check("todos los errores se quedan en pantalla con pause",
      BAT.count("pause") >= 2 and BAT.rstrip().endswith("exit /b 1")
      and "pause\nexit /b 1" in BAT.replace("\r\n", "\n"))

print()
print("=" * 78)
print("LA FIRMA DE CODIGO")
print("=" * 78)

#  Desde 2023 los certificados nuevos no vienen como archivo: la llave privada tiene que
#  vivir en un token USB o en un HSM. Por eso hacen falta las dos formas.
check("se puede firmar con certificado en archivo y con token USB",
      "CADLINK_FIRMA_PFX" in BAT
      and "CADLINK_FIRMA_NOMBRE" in BAT
      and ":firmar_archivo" in BAT
      and ":firmar_almacen" in BAT)

#  SE FIRMAN LOS DOS, y en ese orden: si se firma solo el instalador, Windows marca el
#  .exe cuando el cliente lo abre.
check("se firman el ejecutable y el instalador",
      'call :firmar "%PUBLICADO%\\CadLink.exe"' in BAT
      and 'call :firmar "%SETUPEXE%"' in BAT
      and BAT.index('call :firmar "%PUBLICADO%\\CadLink.exe"')
          < BAT.index('call :firmar "%SETUPEXE%"'))

#  EL SELLO DE TIEMPO NO ES OPCIONAL: sin el, la firma deja de valer el dia que el
#  certificado expira, y los instaladores ya repartidos empiezan a dar el aviso azul.
check("con sello de tiempo", "/tr %SELLO%" in BAT and BAT.count("/tr %SELLO%") == 2)

#  Y SI NO HAY CERTIFICADO, se avisa en lugar de repartir en silencio algo que Windows va
#  a marcar como sospechoso.
check("y si no hay certificado, se avisa",
      ":sin_firmar" in BAT and "Windows protegio tu PC" in BAT)

print()
print("=" * 78)
print("LO QUE SE ENTREGA Y LO QUE FALTA, ESCRITO")
print("=" * 78)

check("hay un contrato de licencia y el instalador lo ensena",
      bool(EULA) and "LicenseFile=LICENCIA.txt" in ISS)

#  ES UNA PLANTILLA Y LO DICE. Un contrato de licencia de un programa de calculo
#  estructural lo revisa un abogado, no se copia de un repositorio.
EULA_PLANO = prosa(EULA)

check("y dice que es una plantilla que hay que revisar con un abogado",
      "NO ES ASESORIA LEGAL" in EULA_PLANO and "ABOGADO" in EULA_PLANO.upper())

#  LAS DOS CLAUSULAS QUE IMPORTAN EN UN PROGRAMA DE ESTRUCTURAS.
check("el contrato dice que el resultado lo revisa y lo firma un ingeniero",
      "revisado y firmado por un ingeniero" in EULA_PLANO)

check("y que ningun proyecto del cliente sale de su computadora",
      "NO se manda ningun proyecto" in EULA_PLANO)

check("hay guia de distribucion", bool(DOC))

#  LO QUE FALTA TIENE QUE ESTAR ESCRITO, o se descubre cobrando: el servidor de fabrica
#  regala una licencia interna permanente al PRIMER equipo que active, y en internet ese
#  primer equipo es un desconocido.
check("la guia avisa del ajuste que regala licencias en internet",
      "AUTO_INTERNAL_FIRST_MACHINE" in DOC)

#  Y DEL DESACUERDO ENTRE EL README -30 dias de prueba- Y EL CODIGO -1 dia-.
check("y del desacuerdo de los dias de prueba",
      "TRIAL_DAYS" in DOC)

#  Y DE QUE EL WEBHOOK DE PAGOS, TAL COMO ESTA, NO VERIFICA UNA FIRMA DE STRIPE.
check("y de que el webhook de pagos todavia no habla con una pasarela real",
      "_parse_event" in DOC and "Stripe-Signature" in DOC)

#  Y DE QUE «LIBERAR ESTE EQUIPO» NO LIBERA EL ASIENTO EN EL SERVIDOR.
check("y de que dar de baja un equipo no libera su asiento",
      "/v1/deactivate" in DOC)

print()
print("=" * 78)
print("PRODISIS: LOS DATOS INCLUIDOS (AVISO) Y NADA SUELTO NI CON QUE DESCIFRARLO")
print("=" * 78)

#  ═══════════════════════════════════════════════════════════════════════════════════
#  LOS DATOS DE PELIGRO DE PRODISIS (INEEL/CFE). Hasta la ronda 14 no iban en el paquete
#  (solo el «modo usuario»: el usuario captura la a0r y la c que le da su PRODISIS). En la
#  ronda 15 el usuario pidio que CadLink los traiga incluidos para probar («ya lo debe
#  traer mi programa de una vez incluido»), sabiendo que son de INEEL/CFE y que el
#  repositorio es publico: van ya descifrados, como recurso de CadLink.Memorias
#  (Sismo/prodisis-peligro.bin, que lee Sismo/Prodisis.cs). Eso NO falla, pero se avisa
#  en grande (AVISO_PRODISIS, abajo): un paquete que los lleva NO ES PARA CLIENTES. Para
#  quitarlos: RespuestaEnRocaDeHoja.ConProdisisIncluido = false y sacar el recurso del
#  .csproj.
#
#  Se revisa lo que se empaqueta: client/src (todo lo que publica el .bat sale de ahi),
#  installer/ y las carpetas de fuera que el .csproj de la app copia al paquete
#  (mdoc-viento). Sin bin/ ni obj/: lo compilado sale de las fuentes, y el runtime de
#  .NET que va en el paquete autocontenido trae sus propias palabras.
#
#  Sigue fallando con:
#    - archivos .bix, .bix.raw o .enc (las mallas de PRODISIS, cifradas o no) o una
#      carpeta de la ubicacion de PRODISIS, tambien dentro de un .zip, .xlsx, .xlsm o .docx;
#    - los textos de su lector: la clave con que vienen cifradas (la palabra en ingles
#      para «contraseña», con mayuscula, como palabra suelta), el proveedor de DES de
#      .NET y el nombre de la carpeta de sus datos.
#  La palabra de la clave hoy no aparece en nada de lo que se empaqueta (el unico uso
#  legitimo en el repositorio es el nombre del control de WPF para contraseñas, en
#  tools/validar.py, que no se empaqueta; como palabra suelta tampoco lo alcanzaria).
#
#  Las palabras se arman aqui por pedazos: este archivo tambien esta en el repositorio
#  publico y no debe traerlas tal cual.
#  ═══════════════════════════════════════════════════════════════════════════════════
import zipfile

CLAVE_DE_PRODISIS = "Pass" + "word"
PROVEEDOR_DES = "DESCrypto" + "ServiceProvider"
CARPETA_DE_DATOS = "prodisis" + "_datos"
CARPETA_DE_UBICACION = "ubicacion" + "_prodisis"
EXTENSIONES_DE_MALLAS = (".bix", ".bix.raw", ".enc")
SIN_REVISAR = {"bin", "obj", ".vs", ".git", "node_modules", "__pycache__"}

TEXTOS_PROHIBIDOS = [
    (re.compile(rb"(?<![A-Za-z0-9_])" + CLAVE_DE_PRODISIS.encode() + rb"(?![A-Za-z0-9_])"), "la clave del lector de PRODISIS"),
    (re.compile(PROVEEDOR_DES.encode()), "el proveedor de DES del lector de PRODISIS"),
    (re.compile(CARPETA_DE_DATOS.encode(), re.IGNORECASE), "la carpeta de los datos de PRODISIS"),
    (re.compile(CARPETA_DE_UBICACION.encode(), re.IGNORECASE), "la carpeta de la ubicacion de PRODISIS"),
]


def carpetas_que_se_empaquetan(raiz=RAIZ):
    """client/src, installer/ y las carpetas de fuera de client/ que el .csproj de la app incluye («..\\..\\..\\mdoc-viento\\...»)."""
    carpetas = ["client/src", "installer"]
    csproj = ""
    ruta_csproj = os.path.join(raiz, "client", "src", "CadLink.App", "CadLink.App.csproj")

    if os.path.exists(ruta_csproj):
        with open(ruta_csproj, encoding="utf-8", errors="replace") as f:
            csproj = f.read()

    for m in re.finditer(r'Include="\.\.\\\.\.\\\.\.\\([^\\"*;]+)\\', csproj):
        if m.group(1) not in carpetas:
            carpetas.append(m.group(1))

    return carpetas


def es_malla(nombre):
    n = nombre.lower().replace("\\", "/")
    return n.endswith(EXTENSIONES_DE_MALLAS) or ("/" + CARPETA_DE_UBICACION + "/") in ("/" + n + "/") or n.split("/")[-1] == CARPETA_DE_UBICACION


def textos_en(datos):
    return [que for rx, que in TEXTOS_PROHIBIDOS if rx.search(datos)]


def hallazgos_de_prodisis(raiz=RAIZ):
    """Lo que no puede ir en el paquete: (ruta relativa, por que)."""
    res = []

    for carpeta in carpetas_que_se_empaquetan(raiz):
        base = os.path.join(raiz, carpeta)

        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [d for d in dirnames if d not in SIN_REVISAR]
            rel_dir = os.path.relpath(dirpath, raiz).replace("\\", "/")

            if os.path.basename(dirpath).lower() == CARPETA_DE_UBICACION:
                res.append((rel_dir, "carpeta de la ubicacion de PRODISIS"))

            for nombre in filenames:
                ruta = os.path.join(dirpath, nombre)
                rel = os.path.relpath(ruta, raiz).replace("\\", "/")

                if es_malla(nombre):
                    res.append((rel, "malla de PRODISIS (.bix, .bix.raw o .enc)"))
                    continue

                try:
                    with open(ruta, "rb") as f:
                        datos = f.read()
                except OSError:
                    continue

                for que in textos_en(datos):
                    res.append((rel, que))

                # Los libros y los .zip: sus partes, una por una (vienen comprimidas).
                if datos[:2] == b"PK":
                    try:
                        with zipfile.ZipFile(ruta) as z:
                            for e in z.infolist():
                                if es_malla(e.filename):
                                    res.append((rel + "!" + e.filename, "malla de PRODISIS dentro del archivo"))
                                elif e.file_size < 50_000_000:
                                    for que in textos_en(z.read(e)):
                                        res.append((rel + "!" + e.filename, que))
                    except (zipfile.BadZipFile, OSError, RuntimeError, NotImplementedError):
                        pass

    return res


#  Los datos incluidos a proposito: el recurso de CadLink.Memorias (y si el .csproj lo mete en el
#  ensamblado). Se avisa; no falla.
RECURSO_PRODISIS = "client/src/CadLink.Memorias/Sismo/prodisis-peligro.bin"


def lleva_prodisis(raiz=RAIZ):
    """Si el paquete lleva los datos de PRODISIS incluidos (el recurso existe y el .csproj lo mete)."""
    csproj = os.path.join(raiz, "client", "src", "CadLink.Memorias", "CadLink.Memorias.csproj")

    if not os.path.exists(os.path.join(raiz, *RECURSO_PRODISIS.split("/"))) or not os.path.exists(csproj):
        return False

    with open(csproj, encoding="utf-8", errors="replace") as f:
        return "prodisis-peligro.bin" in f.read()


LLEVA_PRODISIS = lleva_prodisis()

if LLEVA_PRODISIS:
    print("  " + "!" * 76)
    print("  !! AVISO: ESTE PAQUETE LLEVA LOS DATOS DE PELIGRO DE PRODISIS 4 (INEEL/CFE).")
    print("  !! Van incluidos a proposito, para probar el calculo de a0r (" + RECURSO_PRODISIS + ").")
    print("  !! NO ES PARA CLIENTES: no lo repartas fuera de tu equipo. Para quitarlos:")
    print("  !! RespuestaEnRocaDeHoja.ConProdisisIncluido = false y saca el recurso del .csproj.")
    print("  " + "!" * 76)

HALLAZGOS_PRODISIS = hallazgos_de_prodisis()
check("nada de PRODISIS suelto en lo que se empaqueta (client/src, installer, " + ", ".join(carpetas_que_se_empaquetan()[2:]) +
      "): ni mallas .bix/.bix.raw/.enc ni su carpeta, ni la clave, el proveedor de DES o la carpeta de su lector"
      + (" (los datos incluidos a proposito, " + RECURSO_PRODISIS + ", se avisan arriba)" if LLEVA_PRODISIS else ""),
      not HALLAZGOS_PRODISIS, "; ".join(f"{r}: {q}" for r, q in HALLAZGOS_PRODISIS[:8]))

#  Y LA REVISION SI ENCUENTRA LO QUE BUSCA: una copia de mentira del repositorio con
#  cada cosa prohibida (en un temporal; el repositorio no se toca).
import tempfile

with tempfile.TemporaryDirectory() as tmp:
    os.makedirs(os.path.join(tmp, "client", "src", "CadLink.App"))
    os.makedirs(os.path.join(tmp, "installer", CARPETA_DE_UBICACION))
    with open(os.path.join(tmp, "client", "src", "CadLink.App", "CadLink.App.csproj"), "w", encoding="utf-8") as f:
        f.write('<None Include="..\\..\\..\\mdoc-viento\\**\\*.py" />')
    os.makedirs(os.path.join(tmp, "mdoc-viento"))
    with open(os.path.join(tmp, "client", "src", "file000.bix"), "wb") as f:
        f.write(b"\0")
    with open(os.path.join(tmp, "client", "src", "Lector.cs"), "w", encoding="utf-8") as f:
        f.write('var k = "' + CLAVE_DE_PRODISIS + '"; var d = new ' + PROVEEDOR_DES + '();')
    with open(os.path.join(tmp, "mdoc-viento", "a.py"), "w", encoding="utf-8") as f:
        f.write("RUTA = '" + CARPETA_DE_DATOS + "'")
    with zipfile.ZipFile(os.path.join(tmp, "installer", "x.zip"), "w") as z:
        z.writestr("mallas/file001.bix.raw", b"\0")
    with open(os.path.join(tmp, "client", "src", "Bien.cs"), "w", encoding="utf-8") as f:
        f.write("var caja = new " + CLAVE_DE_PRODISIS + "Box(); // " + CLAVE_DE_PRODISIS.lower())
    os.makedirs(os.path.join(tmp, "client", "src", "CadLink.Memorias", "Sismo"))
    with open(os.path.join(tmp, *RECURSO_PRODISIS.split("/")), "wb") as f:
        f.write(b"\x1f\x8b")
    sin_csproj = lleva_prodisis(tmp)
    with open(os.path.join(tmp, "client", "src", "CadLink.Memorias", "CadLink.Memorias.csproj"), "w", encoding="utf-8") as f:
        f.write('<EmbeddedResource Include="Sismo\\prodisis-peligro.bin" />')
    con_csproj = lleva_prodisis(tmp)
    de_prueba = {(r, q) for r, q in hallazgos_de_prodisis(tmp)}
    esperados = {"client/src/file000.bix", "client/src/Lector.cs", "mdoc-viento/a.py", "installer/" + CARPETA_DE_UBICACION,
                 "installer/x.zip!mallas/file001.bix.raw"}

check("y la revision encuentra cada cosa (en una copia de mentira): la malla, la clave y el proveedor, la carpeta de sus datos en mdoc-viento, "
      "la de la ubicacion y una malla dentro de un .zip; el control de WPF para contraseñas no",
      esperados <= {r for r, _ in de_prueba} and not any(r == "client/src/Bien.cs" for r, _ in de_prueba)
      and sum(1 for r, _ in de_prueba if r == "client/src/Lector.cs") == 2,
      "; ".join(sorted(f"{r}: {q}" for r, q in de_prueba)))
check("y los datos incluidos a proposito (el recurso en el .csproj de CadLink.Memorias) se avisan sin fallar; el recurso solo, sin el .csproj, no",
      con_csproj and not sin_csproj and not any(r == RECURSO_PRODISIS for r, _ in de_prueba))

print()
print("=" * 78)

if fallos:
    print(f"FALLARON {len(fallos)} COMPROBACIONES:")

    for f in fallos:
        print("  -", f)

    print("=" * 78)
    raise SystemExit(1)

print("OK: el instalador se arma solo, no se lleva secretos y no pisa al cliente.")

if LLEVA_PRODISIS:
    print("AVISO: lleva los datos de PRODISIS 4 (INEEL/CFE) incluidos: este paquete NO ES PARA CLIENTES.")

print("=" * 78)
