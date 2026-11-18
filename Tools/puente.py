# Maneja el Unity que YA esta abierto con este proyecto, sin tocar el raton.
# (Si el proyecto esta cerrado, usa Tools/unity_lote.py en su lugar.)
#
# Uso:
#   python Tools/puente.py activar        -> trae Unity al frente un instante para que recompile (solo la primera vez)
#   python Tools/puente.py estado         -> en Play / compilando / escena abierta / cambios sin guardar
#   python Tools/puente.py refrescar      -> importa los cambios de disco y recompila; informa de errores
#   python Tools/puente.py construir      -> menu "Cliker > Construir TODO" (crea solo lo que falte)
#   python Tools/puente.py regenerar      -> regenera escena, prefabs base y catalogos (PISA lo generado)
#   python Tools/puente.py pruebas-edit   -> pruebas EditMode
#   python Tools/puente.py pruebas-play   -> pruebas PlayMode (partida completa + capturas en Logs/Capturas)
#
# Un segundo argumento opcional es el tiempo maximo de espera en segundos.
# El puente es Assets/Cliker/Editor/Puente/PuenteCliker.cs y se comunica por
# archivos en Library/PuenteCliker. Nunca guarda ni descarta escenas: si la
# escena abierta tiene cambios sin guardar, se niega y lo dice.
import os
import subprocess
import sys
import time

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CARPETA = os.path.join(RAIZ, "Library", "PuenteCliker")
ORDEN = os.path.join(CARPETA, "orden.txt")
RESULTADO = os.path.join(CARPETA, "resultado.txt")
ARRANQUE = os.path.join(CARPETA, "arranque.txt")
ESPERAS = {"estado": 30, "refrescar": 300, "construir": 300, "regenerar": 300, "pruebas-edit": 300, "pruebas-play": 600}


def activar(espera):
    """Trae al frente la ventana de Unity de este proyecto para que detecte los cambios y recompile."""
    antes = os.path.getmtime(ARRANQUE) if os.path.exists(ARRANQUE) else 0
    script = (
        "$p = Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | "
        "Where-Object { $_.CommandLine -match '-projectpath' -and $_.CommandLine -notmatch 'AssetImportWorker' -and "
        "$_.CommandLine.Replace('\"','') -match [regex]::Escape('" + RAIZ + "') + '(\\s|$)' } | Select-Object -First 1; "
        "if (-not $p) { 'NO_ABIERTO'; exit } "
        "$null = (New-Object -ComObject WScript.Shell).AppActivate([int]$p.ProcessId); 'ACTIVADO ' + $p.ProcessId"
    )
    salida = subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True).stdout.strip()
    print(salida)
    if "NO_ABIERTO" in salida:
        sys.exit("Este proyecto no esta abierto en Unity. Usa Tools/unity_lote.py.")
    limite = time.time() + espera
    while time.time() < limite:
        if os.path.exists(ARRANQUE) and os.path.getmtime(ARRANQUE) > antes:
            print("Puente listo (scripts recargados).")
            return
        time.sleep(1)
    print("Unity no recargo scripts en %d s. Si tiene desactivado el Auto Refresh, pulsa Ctrl+R en Unity." % espera)
    sys.exit(2)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__ or "Falta la orden.")
    orden = sys.argv[1]
    espera = int(sys.argv[2]) if len(sys.argv) > 2 else ESPERAS.get(orden, 120)

    if orden == "activar":
        activar(espera)
        return

    if not os.path.exists(ARRANQUE):
        sys.exit("El puente no esta activo. Lanza primero:  python Tools/puente.py activar")

    os.makedirs(CARPETA, exist_ok=True)
    if os.path.exists(RESULTADO):
        os.remove(RESULTADO)
    with open(ORDEN, "w", encoding="utf-8") as f:
        f.write(orden)

    limite = time.time() + espera
    while time.time() < limite:
        if os.path.exists(RESULTADO):
            time.sleep(0.3)  # deja terminar la escritura
            with open(RESULTADO, encoding="utf-8-sig", errors="replace") as f:
                texto = f.read()
            print(texto)
            sys.exit(0 if texto.startswith("OK") or (texto.startswith("PRUEBAS") and "fallidas=0" in texto) or orden == "estado" else 1)
        time.sleep(0.5)

    print("Sin respuesta de Unity en %d s (¿esta minimizado, en un dialogo o compilando?)." % espera)
    sys.exit(2)


if __name__ == "__main__":
    main()
