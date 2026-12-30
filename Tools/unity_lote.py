# Lanza Unity en modo lote (sin ventana) sobre este proyecto.
#
# Uso:
#   python Tools/unity_lote.py construir      -> menu "Cliker > Construir TODO" (crea solo lo que falte)
#   python Tools/unity_lote.py regenerar      -> regenera escena, prefabs base y catalogos (PISA lo generado)
#   python Tools/unity_lote.py pruebas-edit   -> pruebas EditMode (logica)
#   python Tools/unity_lote.py pruebas-play   -> pruebas PlayMode (partida completa + capturas en Logs/Capturas)
#
# REQUISITO: el proyecto debe estar CERRADO en el editor de Unity (puede haber
# otros proyectos abiertos). Tarda entre 1 y 5 minutos segun lo que haya que importar.
import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def version_unity():
    with open(os.path.join(RAIZ, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as f:
        return re.search(r"m_EditorVersion: (\S+)", f.read()).group(1)


def ruta_unity():
    """Busca el Unity.exe de la version del proyecto. No depende de ninguna ruta de un PC concreto.

    Orden: variable de entorno UNITY_EXE (ruta completa a Unity.exe), carpeta de instalacion
    elegida en Unity Hub, y la carpeta por defecto de Unity Hub en cada disco.
    """
    version = version_unity()
    directa = os.environ.get("UNITY_EXE")
    if directa and os.path.exists(directa):
        return directa

    carpetas = []
    try:
        with open(os.path.join(os.environ.get("APPDATA", ""), "UnityHub", "secondaryInstallPath.json"), encoding="utf-8") as f:
            elegida = json.load(f)
        if isinstance(elegida, str) and elegida:
            carpetas.append(elegida)
    except (OSError, ValueError):
        pass
    carpetas.append(os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "Unity", "Hub", "Editor"))
    for letra in "CDEFG":
        carpetas.append(letra + r":\Program Files\Unity\Hub\Editor")
        carpetas.append(letra + r":\Unity\Hub\Editor")

    for carpeta in carpetas:
        ruta = os.path.join(carpeta, version, "Editor", "Unity.exe")
        if os.path.exists(ruta):
            return ruta
    sys.exit("No se encontro Unity " + version + ". Instalalo desde Unity Hub (esa version exacta) o indica "
             "donde esta con la variable de entorno UNITY_EXE (ruta completa a Unity.exe).")


def proyecto_abierto():
    """True si Unity tiene este proyecto abierto. Un cierre anormal de Unity deja el archivo de
    bloqueo huerfano: Unity lo mantiene tomado mientras esta abierto, asi que si se deja abrir
    para escritura es que no hay nadie usandolo."""
    bloqueo = os.path.join(RAIZ, "Temp", "UnityLockfile")
    if not os.path.exists(bloqueo):
        return False
    try:
        with open(bloqueo, "a"):
            pass
        return False
    except OSError:
        return True


def resumen_log(ruta_log, patrones):
    if not os.path.exists(ruta_log):
        print("(no hay log)")
        return
    vistos = []
    with open(ruta_log, encoding="utf-8", errors="replace") as f:
        for linea in f:
            linea = linea.rstrip()
            if any(re.search(p, linea) for p in patrones) and linea not in vistos:
                vistos.append(linea)
    for linea in vistos[:80]:
        print("  " + linea[:400])
    if len(vistos) > 80:
        print("  ... (%d lineas mas)" % (len(vistos) - 80))


def resumen_pruebas(ruta_xml):
    if not os.path.exists(ruta_xml):
        print("No se genero el archivo de resultados: las pruebas no llegaron a ejecutarse (mira el log).")
        return 1
    raiz = ET.parse(ruta_xml).getroot()
    print("PRUEBAS: total=%s  correctas=%s  fallidas=%s  omitidas=%s" % (
        raiz.get("total"), raiz.get("passed"), raiz.get("failed"), raiz.get("skipped")))
    for caso in raiz.iter("test-case"):
        if caso.get("result") == "Failed":
            mensaje = caso.find("failure/message")
            print("  FALLA " + caso.get("fullname"))
            if mensaje is not None and mensaje.text:
                print("        " + mensaje.text.strip().replace("\n", "\n        ")[:900])
    return 0 if raiz.get("failed") == "0" else 1


def main():
    if len(sys.argv) < 2 or sys.argv[1] not in ("construir", "regenerar", "pruebas-edit", "pruebas-play"):
        sys.exit(__doc__ or "Uso: unity_lote.py construir|regenerar|pruebas-edit|pruebas-play")

    modo = sys.argv[1]

    if proyecto_abierto():
        sys.exit("El proyecto esta abierto en Unity. Cierralo y vuelve a lanzar esto.")

    os.makedirs(os.path.join(RAIZ, "Logs"), exist_ok=True)
    log = os.path.join(RAIZ, "Logs", "lote_" + modo + ".log")
    orden = [ruta_unity(), "-batchmode", "-projectPath", RAIZ, "-logFile", log]
    xml = None

    if modo in ("construir", "regenerar"):
        metodo = "ConstructorCliker.ConstruirDesdeLote" if modo == "construir" else "ConstructorCliker.RegenerarDesdeLote"
        orden += ["-quit", "-executeMethod", metodo]
    else:
        plataforma = "EditMode" if modo == "pruebas-edit" else "PlayMode"
        xml = os.path.join(RAIZ, "Logs", "resultados_" + modo + ".xml")
        if os.path.exists(xml):
            os.remove(xml)
        orden += ["-runTests", "-testPlatform", plataforma, "-testResults", xml]

    codigo = subprocess.run(orden).returncode
    print("Unity termino con codigo %d (log: %s)" % (codigo, os.path.relpath(log, RAIZ)))

    resumen_log(log, [r"error CS\d+", r"^ConstructorCliker:", r"Exception\b", r"NullReference", r"No valid Unity Editor license", r"Aborting batchmode",
                      r"Scripts have compiler errors", r"is missing the class attribute", r"No script asset"])

    if codigo == 198:
        print("Unity no tiene una licencia activa en este PC: abre Unity Hub, inicia sesion y comprueba "
              "en Preferences > Licenses que hay una licencia activa. Despues vuelve a lanzar esto.")

    if xml:
        codigo = resumen_pruebas(xml) or codigo

    sys.exit(codigo)


if __name__ == "__main__":
    main()
