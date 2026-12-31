"""Caza el CS1579 de .NET 10 con `arreglo.Reverse()` sin compilar con .NET 10.

POR QUE EXISTE ESTE SCRIPT
--------------------------
Con el SDK de .NET 10 (C# 14) un arreglo se convierte solo a Span<T>, y entonces
`arreglo.Reverse()` ya no es el Reverse de LINQ (que regresa la lista al reves) sino
MemoryExtensions.Reverse(Span<T>), que voltea en su lugar y regresa void. Lo que con .NET 8
compilaba, en la PC del usuario dio:

    MapaSismicoEnLaMemoria.cs(183,27): error CS1579: La instruccion foreach no puede
    funcionar en variables de tipo "void"...

por `foreach (var z in Zonas.Reverse())` con `Zonas` un string[]. Aqui solo hay .NET 8 y 9,
asi que la compilacion no lo ve. La forma que sirve en todos es `Enumerable.Reverse(arreglo)`.

COMO LO HACE
------------
En cada .cs de client/ y tools/ busca `X.Reverse()` usado como valor (no la instruccion
`lista.Reverse();`, que con una List<T> esta bien) donde X es un arreglo: declarado en el
mismo archivo como `T[] X`, `X = new[]`, `X = new T[...]` o `X = ....ToArray()`, o una
expresion que da arreglo (`...ToArray().Reverse()`, `GetBytes(...).Reverse()`).
"""

import os
import re
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

USO = re.compile(r"([A-Za-z_][A-Za-z0-9_]*)\s*\.\s*Reverse\s*\(\s*\)")
EXPRESION = re.compile(r"(\.ToArray\s*\(\s*\)|GetBytes\s*\([^()]*\)|new\s*\[\s*\]\s*\{[^{}]*\})\s*\.\s*Reverse\s*\(\s*\)")


def es_arreglo(codigo, nombre):
    n = re.escape(nombre)
    return bool(
        re.search(r"\[\s*\]\??\s+" + n + r"\b", codigo)
        or re.search(r"\b" + n + r"\s*=\s*new\s*(?:[A-Za-z0-9_<>,.?]+\s*)?\[", codigo)
        or re.search(r"\b" + n + r"\s*=[^;]*\.ToArray\s*\(\s*\)\s*;", codigo)
    )


def sin_comentarios(codigo):
    codigo = re.sub(r"/\*.*?\*/", "", codigo, flags=re.S)
    return re.sub(r"//[^\n]*", "", codigo)


def revisar(ruta):
    with open(ruta, encoding="utf-8-sig", errors="replace") as f:
        codigo = sin_comentarios(f.read())
    hallados = []
    for i, linea in enumerate(codigo.split("\n"), 1):
        for m in USO.finditer(linea):
            despues = linea[m.end():].lstrip()
            antes = linea[:m.start()].strip()
            # `lista.Reverse();` como instruccion: voltea en su lugar (List<T> o arreglo), esta bien.
            if despues.startswith(";") and (antes == "" or antes.endswith("{") or antes.endswith("}")):
                continue
            if es_arreglo(codigo, m.group(1)):
                hallados.append((i, linea.strip()))
        if EXPRESION.search(linea):
            hallados.append((i, linea.strip()))
    return hallados


def main():
    malos = []
    for base in ("client", "tools"):
        for d, carpetas, archivos in os.walk(os.path.join(RAIZ, base)):
            carpetas[:] = [c for c in carpetas if c not in ("bin", "obj", "node_modules", ".git")]
            for a in archivos:
                if a.endswith(".cs"):
                    ruta = os.path.join(d, a)
                    for i, linea in revisar(ruta):
                        malos.append(f"  {os.path.relpath(ruta, RAIZ)}({i}): {linea}")
    print("=" * 78)
    print(" arreglo.Reverse() como valor (CS1579 con .NET 10): usar Enumerable.Reverse(arreglo)")
    print("=" * 78)
    if malos:
        print("\n".join(malos))
        print(f" FALLA: {len(malos)}")
        return 1
    print(" Todo correcto.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
