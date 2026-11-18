# Simulador de balance de Cliker-Idle-Inferno.
#
# Uso:  python Tools/simular_balance.py [factor_amortizacion] [divisor_almas] [exponente] [bono_por_alma]
#
# Simula a un jugador "eficiente" (compra siempre lo que antes se amortiza) a lo
# largo de varias vidas con prestigio, y dice cuanto tarda en llegar a cada
# edificio. Sirve para ajustar numeros de diseno ANTES de probarlos en Unity.
#
# Es una aproximacion: no modela clics, gacha ni logros uno a uno, sino como
# multiplicadores medios (ver MULT_EXTRA). Usalo para comparar curvas, no como
# prediccion exacta.
import math
import sys

COSTO = [10, 80, 650, 5500, 48000, 420000, 4e6, 42e6, 5e8, 6.5e9, 9e10, 1.35e12, 2.1e13,
         3.4e14, 5.8e15, 1e17, 1.8e18, 3.3e19, 6.2e20, 1.2e22, 2.4e23]
MULT = 1.15
METAS = [10, 25, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 550, 600, 650]
MULT_MEJORA = [12, 60, 300, 1500, 7500, 37500, 187500, 937500, 4687500, 23437500, 117187500,
               585937500, 2929687500, 14648437500, 73242187500]
# Infraestructura: (metrica, reqBase, multReq, costoBase, multCosto), 10 niveles, +5% c/u
INFRA = [("edif", 10, 1.8, 1000, 3), ("edif", 50, 1.8, 5000, 3), ("prod", 10, 6, 500, 4),
         ("actual", 100, 8, 800, 4), ("hist", 1000, 8, 3000, 4)]
# Mejoras generales de produccion: (edificios totales necesarios, costo, multiplicador)
GENERALES = [(25, 5e3, 1.25), (60, 1e5, 1.25), (120, 5e6, 1.5), (200, 1e9, 1.5), (300, 5e11, 1.5),
             (450, 1e15, 2), (650, 1e19, 2), (900, 1e23, 2)]

FACTOR = float(sys.argv[1]) if len(sys.argv) > 1 else 1.9      # crecimiento de la amortizacion por edificio
DIVISOR = float(sys.argv[2]) if len(sys.argv) > 2 else 1e9     # agonia para la primera alma
EXPONENTE = float(sys.argv[3]) if len(sys.argv) > 3 else 0.5
BONO_ALMA = float(sys.argv[4]) if len(sys.argv) > 4 else 0.02
MULT_EXTRA = 1.6        # media de eventos + logros + aspectos para un jugador semi-activo
MEMORIA_MULT = 1.15     # mejora de prestigio "Memoria del condenado" por nivel (max 20)


def redondear(x):
    if x <= 0: return 0
    e = math.floor(math.log10(x))
    return round(x / 10 ** (e - 1)) * 10 ** (e - 1)


PROD = [redondear(COSTO[i] / (10 * FACTOR ** i)) for i in range(21)]


def fmt_t(s):
    if s < 60: return f"{s:.0f} s"
    if s < 3600: return f"{s/60:.1f} min"
    if s < 86400: return f"{s/3600:.1f} h"
    return f"{s/86400:.1f} dias"


def vida(almas_totales, memoria, t0, total0, primera, limite_t):
    n = 21
    cant = [0] * n
    niv = [0] * n
    infra = [0] * 5
    gen = 0
    agonia = 0.0
    hist = 0.0
    total = total0
    t = t0
    inicio = t0

    def global_mult():
        g = 1.0
        for k in range(gen): g *= GENERALES[k][2]
        return (1 + 0.05 * sum(infra)) * g * (1 + BONO_ALMA * almas_totales) * MEMORIA_MULT ** memoria * MULT_EXTRA

    while t < limite_t:
        gm = global_mult()
        base = sum(cant[i] * PROD[i] * 2 ** niv[i] for i in range(n))
        r = base * gm + 4.0  # 4 clics/s de 1 de agonia (irrelevante pasado el minuto)
        mejor = None
        for i in range(n):
            c = math.ceil(COSTO[i] * MULT ** cant[i])
            dp = PROD[i] * 2 ** niv[i] * gm
            s = c / r + c / dp
            if mejor is None or s < mejor[0]: mejor = (s, c, "u", i, c)
            if niv[i] < 15 and cant[i] >= METAS[niv[i]]:
                c2 = math.ceil(COSTO[i] * MULT_MEJORA[niv[i]])
                dp2 = cant[i] * PROD[i] * 2 ** niv[i] * gm
                s2 = c2 / r + c2 / dp2
                if s2 < mejor[0]: mejor = (s2, c2, "m", i, c2)
        tot = sum(cant)
        for k, (met, rb, mr, cb, mc) in enumerate(INFRA):
            if infra[k] >= 10 or base <= 0: continue
            req = rb * mr ** infra[k]
            c3 = math.ceil(cb * mc ** infra[k])
            esp = c3
            if met == "edif" and tot < req: continue
            if met == "prod" and base * gm < req: continue
            if met == "hist" and hist < req: continue
            if met == "actual": esp = max(c3, req)
            dp3 = base * gm * 0.05 / (1 + 0.05 * sum(infra))
            s3 = esp / r + c3 / dp3
            if s3 < mejor[0]: mejor = (s3, c3, "i", k, esp)
        if gen < len(GENERALES) and tot >= GENERALES[gen][0] and base > 0:
            c4 = GENERALES[gen][1]
            dp4 = base * gm * (GENERALES[gen][2] - 1)
            s4 = c4 / r + c4 / dp4
            if s4 < mejor[0]: mejor = (s4, c4, "g", 0, c4)

        _, costo, tipo, idx, objetivo = mejor

        # Decision de renacer: si esperar a la proxima compra tarda mas que
        # rehacer lo andado con el bono nuevo, se renace.
        posibles = math.floor((total / DIVISOR) ** EXPONENTE) if total >= DIVISOR else 0
        ganables = posibles - almas_totales
        espera = max(0.0, (objetivo - agonia) / r)
        if ganables >= max(3, almas_totales * 1.0) and (t - inicio) > 1800 and espera > 120:
            return t, total, ganables, cant

        if agonia < objetivo:
            dt = (objetivo - agonia) / r
            if t + dt > limite_t:
                return limite_t, total, 0, cant
            t += dt; agonia += r * dt; hist += r * dt; total += r * dt
        agonia -= costo
        if tipo == "u":
            cant[idx] += 1
            if primera[idx] is None: primera[idx] = t
        elif tipo == "m": niv[idx] += 1
        elif tipo == "i": infra[idx] += 1
        else: gen += 1
    return t, total, 0, cant


def main():
    print(f"FACTOR={FACTOR}  DIVISOR={DIVISOR:g}  EXPONENTE={EXPONENTE}  BONO_ALMA={BONO_ALMA}")
    print("produccionBase:", ", ".join(f"{p:g}" for p in PROD))
    primera = [None] * 21
    t = 0.0; total = 0.0; almas = 0; disponibles = 0; memoria = 0
    limite = 86400 * 120
    vidas = 0
    while t < limite and vidas < 60:
        t, total, ganadas, cant = vida(almas, memoria, t, total, primera, limite)
        vidas += 1
        maximo = max([i + 1 for i in range(21) if cant[i] > 0] or [0])
        print(f"  vida {vidas:2d}: termina a {fmt_t(t):>10}  edificio max {maximo:2d}  total={total:.2e}  almas {almas} -> {almas + ganadas}  memoria={memoria}")
        if ganadas <= 0: break
        almas += ganadas; disponibles += ganadas
        while memoria < 20 and disponibles >= math.ceil(1.6 ** memoria) and math.ceil(1.6 ** memoria) <= disponibles * 0.5:
            disponibles -= math.ceil(1.6 ** memoria); memoria += 1
        if primera[20] is not None and cant[20] >= 50: break
    print("Primera compra de cada edificio (tiempo acumulado):")
    for i, p in enumerate(primera):
        print(f"  Edificio {i+1:02d}: {fmt_t(p) if p is not None else 'no alcanzado en 120 dias'}")


if __name__ == "__main__":
    main()
