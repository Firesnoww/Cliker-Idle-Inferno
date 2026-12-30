# Comprueba que todo el C# de Assets/Cliker compila, SIN abrir Unity (tarda segundos).
#
# Uso:  python Tools/verificar_compilacion.py
#
# Genera un csproj desechable en obj/CheckCliker y lo compila con dotnet.
# Las referencias salen, por este orden:
#   1. del csproj que Unity genera (Cliker.Guardado.Tests.csproj), si existe;
#   2. si no existe (PC nuevo, clon recien bajado), de la instalacion de Unity y de
#      Library/ScriptAssemblies. Para eso el proyecto tiene que haberse abierto en Unity
#      al menos una vez, o haberse lanzado  python Tools/unity_lote.py construir
#
# No sustituye a Unity: no valida los limites entre asmdef ni la serializacion,
# solo que el codigo compila contra las DLL del motor.
import glob
import os
import re
import subprocess
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ORIGEN = os.path.join(RAIZ, "Cliker.Guardado.Tests.csproj")
SALIDA = os.path.join(RAIZ, "obj", "CheckCliker")
ENSAMBLADOS = os.path.join(RAIZ, "Library", "ScriptAssemblies")

EXCLUIR = re.compile(r"NetStandard|MonoBleedingEdge|UnityReferenceAssemblies|\\(mscorlib|netstandard|System[.\w]*|Microsoft[.\w]*)\.dll$", re.I)

# Ensamblados de Unity que el csproj de pruebas no lista pero el juego si usa.
EXTRAS = ["Unity.TextMeshPro", "UnityEngine.UI", "UnityEditor.UI", "Unity.InputSystem"]

# Simbolos minimos cuando no hay csproj de Unity del que copiarlos.
DEFINES_BASE = ("UNITY_6000_0_OR_NEWER;UNITY_2022_3_OR_NEWER;UNITY_INCLUDE_TESTS;UNITY_EDITOR;UNITY_EDITOR_64;UNITY_EDITOR_WIN;"
                "UNITY_STANDALONE;UNITY_STANDALONE_WIN;UNITY_64;UNITY_ASSERTIONS;ENABLE_INPUT_SYSTEM;ENABLE_LEGACY_INPUT_MANAGER;"
                "DEBUG;TRACE;CSHARP_7_3_OR_NEWER")


def referencias_del_csproj():
    with open(ORIGEN, encoding="utf-8-sig") as f:
        texto = f.read()
    refs = [r for r in re.findall(r"<HintPath>(.*?)</HintPath>", texto) if not EXCLUIR.search(r)]
    defines = re.search(r"<DefineConstants>(.*?)</DefineConstants>", texto).group(1)
    return refs, defines


def referencias_de_la_instalacion():
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from unity_lote import ruta_unity

    if not os.path.isdir(ENSAMBLADOS):
        sys.exit("Falta Library/ScriptAssemblies: Unity aun no ha importado este proyecto en este PC.\n"
                 "Abre el proyecto en Unity una vez, o lanza:  python Tools/unity_lote.py construir")
    datos = os.path.join(os.path.dirname(ruta_unity()), "Data")
    refs = sorted(glob.glob(os.path.join(datos, "Managed", "UnityEngine", "*.dll")))
    refs.append(os.path.join(datos, "Managed", "UnityEditor.Graphs.dll"))
    refs += [os.path.join(ENSAMBLADOS, n + ".dll") for n in ("UnityEngine.TestRunner", "UnityEditor.TestRunner")]
    refs += glob.glob(os.path.join(RAIZ, "Library", "PackageCache", "com.unity.ext.nunit@*", "net40", "unity-custom", "nunit.framework.dll"))
    return [r for r in refs if os.path.exists(r)], DEFINES_BASE


def main():
    if os.path.exists(ORIGEN):
        refs, defines = referencias_del_csproj()
    else:
        print("(sin csproj de Unity: uso las DLL de la instalacion de Unity y de Library/ScriptAssemblies)")
        refs, defines = referencias_de_la_instalacion()

    ya = {os.path.basename(r).lower() for r in refs}
    for nombre in EXTRAS:
        ruta = os.path.join(ENSAMBLADOS, nombre + ".dll")
        if os.path.exists(ruta) and os.path.basename(ruta).lower() not in ya:
            refs.append(ruta)

    items = "\n".join(
        '    <Reference Include="%s"><HintPath>%s</HintPath><Private>false</Private></Reference>'
        % (os.path.splitext(os.path.basename(r))[0], r if os.path.isabs(r) else os.path.join(RAIZ, r))
        for r in refs
    )
    csproj = f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <Nullable>disable</Nullable>
    <NoWarn>0169;0649;0414;0067;1701;1702;MSB3277;MSB3243;CS1591</NoWarn>
    <DefineConstants>{defines}</DefineConstants>
    <OutputPath>bin\\</OutputPath>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{os.path.join(RAIZ, 'Assets', 'Cliker')}\\**\\*.cs" />
{items}
  </ItemGroup>
</Project>
"""
    os.makedirs(SALIDA, exist_ok=True)
    destino = os.path.join(SALIDA, "CheckCliker.csproj")
    with open(destino, "w", encoding="utf-8") as f:
        f.write(csproj)

    try:
        r = subprocess.run(["dotnet", "build", destino, "-v", "quiet", "--nologo", "-clp:NoSummary"],
                           capture_output=True, text=True, encoding="utf-8", errors="replace")
    except FileNotFoundError:
        sys.exit("No se encontro 'dotnet'. Instala el SDK de .NET (8 o posterior): https://dotnet.microsoft.com/download")
    lineas = [l for l in (r.stdout + r.stderr).splitlines() if ": error " in l or ": warning CS" in l]
    vistos = []
    for l in lineas:
        l = l.replace(RAIZ + os.sep, "").split(" [")[0]
        if l not in vistos:
            vistos.append(l)
    errores = [l for l in vistos if ": error " in l]
    for l in vistos:
        print(l)
    print("RESULTADO: %s (%d errores, %d avisos)" % ("OK" if r.returncode == 0 else "FALLO", len(errores), len(vistos) - len(errores)))
    if r.returncode != 0 and not errores:
        print((r.stdout + r.stderr)[-3000:])
    sys.exit(r.returncode)


if __name__ == "__main__":
    main()
