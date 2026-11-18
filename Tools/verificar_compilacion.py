# Comprueba que todo el C# de Assets/Cliker compila, SIN abrir Unity (tarda segundos).
#
# Uso:  python Tools/verificar_compilacion.py
#
# Genera un csproj desechable en obj/CheckCliker a partir de las referencias del
# csproj que Unity ya genero (Cliker.Guardado.Tests.csproj) y lo compila con dotnet.
# No sustituye a Unity: no valida los limites entre asmdef ni la serializacion,
# solo que el codigo compila contra las DLL del motor.
import os
import re
import subprocess
import sys

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ORIGEN = os.path.join(RAIZ, "Cliker.Guardado.Tests.csproj")
SALIDA = os.path.join(RAIZ, "obj", "CheckCliker")

EXCLUIR = re.compile(r"NetStandard|MonoBleedingEdge|UnityReferenceAssemblies|\\(mscorlib|netstandard|System[.\w]*|Microsoft[.\w]*)\.dll$", re.I)


def main():
    with open(ORIGEN, encoding="utf-8-sig") as f:
        texto = f.read()

    rutas = re.findall(r"<HintPath>(.*?)</HintPath>", texto)
    refs = [r for r in rutas if not EXCLUIR.search(r)]
    # Ensamblados de Unity que el csproj de pruebas no lista pero el juego si usa.
    extras = ["Unity.TextMeshPro", "UnityEngine.UI", "UnityEditor.UI", "Unity.InputSystem"]
    ya = {os.path.basename(r).lower() for r in refs}
    for nombre in extras:
        ruta = os.path.join(RAIZ, "Library", "ScriptAssemblies", nombre + ".dll")
        if os.path.exists(ruta) and os.path.basename(ruta).lower() not in ya:
            refs.append(ruta)

    defines = re.search(r"<DefineConstants>(.*?)</DefineConstants>", texto).group(1)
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

    r = subprocess.run(["dotnet", "build", destino, "-v", "quiet", "--nologo", "-clp:NoSummary"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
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
