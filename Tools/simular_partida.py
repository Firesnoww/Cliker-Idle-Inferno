# Simulador de UNA partida del roguelite (fase 1: Tributo, Circulos, deuda y bancarrota).
#
# Uso:  python Tools/simular_partida.py [clave=valor ...]
#   ritmo=3 acel=1.9 ciclo=120 tasa=0.10 crecimiento=1.12 expansion=6 mant_min=0.15 mant_max=0.6 bot=eficiente
#
# Bots:
#   eficiente : compra lo que antes se amortiza, guarda para el Tributo y se expande en cuanto puede.
#   pasivo    : juega bien hasta el minuto 'parar' y luego no toca nada (debe acabar en bancarrota).
#   sin_expandir : juega bien pero nunca se expande (debe acabar en bancarrota).
#
# Jugador lento (aproxima a una persona): reaccion=4 compras=2  -> decide cada 4 s y compra 2 cosas como mucho.
#
# Es una aproximacion para comparar curvas, no una prediccion exacta: no modela clics ni eventos.
import math
import sys

COSTO = [10, 80, 650, 5500, 48000, 420000, 4e6, 42e6, 5e8, 6.5e9, 9e10, 1.35e12, 2.1e13,
         3.4e14, 5.8e15, 1e17, 1.8e18, 3.3e19, 6.2e20, 1.2e22, 2.4e23]
PROD = [1, 3.1, 9.6, 31, 110, 350, 1300, 5200, 24000, 120000, 640000, 3.7e6, 2.2e7, 1.4e8,
        9e8, 6e9, 4.1e10, 2.9e11, 2.1e12, 1.6e13, 1.2e14]
MULT = 1.15
METAS = [10, 25, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 550, 600, 650]
MULT_MEJORA = [12, 60, 300, 1500, 7500, 37500, 187500, 937500, 4687500, 23437500, 117187500,
               585937500, 2929687500, 14648437500, 73242187500]
INFRA = [("edif", 10, 1.8, 1000, 3), ("edif", 50, 1.8, 5000, 3), ("prod", 10, 6, 500, 4),
         ("actual", 100, 8, 800, 4), ("hist", 1000, 8, 3000, 4)]
GENERALES = [(25, 5e3, 1.25), (60, 1e5, 1.25), (120, 5e6, 1.5), (200, 1e9, 1.5), (300, 5e11, 1.5),
             (450, 1e15, 2), (650, 1e19, 2), (900, 1e23, 2)]

P = dict(ritmo=3.0, acel=1.9, ciclo=120.0, tasa=0.10, tasa_paso=0.02, crecimiento=1.12, expansion=6.0, conquista=3.0,
         mant_min=0.15, mant_max=0.6, mant_mejora=1.6, reembolso=0.5, credito=0.5, interes=0.10, bot="eficiente",
         parar=15.0, limite_min=600.0, verbose=1, reaccion=1.0, compras=40.0)
for a in sys.argv[1:]:
    k, v = a.split("=")
    P[k] = v if k == "bot" else float(v)

ULTIMO = [5, 10, 15, 21]            # ultimo edificio (1..21) disponible en cada Circulo
REQ_EDIF = [40, 150, 320, 520]      # edificios totales para poder expandirse / conquistar


def fmt_t(s):
    return f"{s:.0f} s" if s < 60 else (f"{s/60:.1f} min" if s < 3600 else f"{s/3600:.2f} h")


def rel(i):
    return P["mant_min"] + (P["mant_max"] - P["mant_min"]) * i / 20.0


def partida():
    n = 21
    PE = [PROD[i] * P["ritmo"] * P["acel"] ** i for i in range(n)]   # produccion efectiva de la partida
    cant = [0] * n; niv = [0] * n; infra = [0] * 5; gen = 0
    agonia = 0.0; hist = 0.0; deuda = 0.0; pico = 0.0
    circ = 0; nciclo = 0; t = 0.0; en_ciclo = 0.0; aviso = False
    ciclos_tot = 0
    ritmo, ciclo = P["ritmo"], P["ciclo"]
    log = []

    def gmult():
        g = 1.0
        for k in range(gen): g *= GENERALES[k][2]
        return (1 + 0.05 * sum(infra)) * g

    def costo_exp(c):
        if c >= 3: return P["expansion"] * COSTO[20] * P["conquista"]           # conquista final
        return P["expansion"] * COSTO[ULTIMO[c]]                    # primer edificio del Circulo siguiente

    def activos():
        return sum(P["reembolso"] * COSTO[i] * (MULT ** cant[i] - 1) / (MULT - 1) for i in range(n))

    dt = 1.0
    while t < P["limite_min"] * 60:
        gm = gmult()
        base = sum(cant[i] * PE[i] * 2 ** niv[i] for i in range(n))
        prod = base * gm + 3.0 * ritmo ** 0.5            # algo de clic al principio
        mant = sum(cant[i] * PE[i] * rel(i) * P["mant_mejora"] ** niv[i] for i in range(n))
        pico = max(pico, prod)
        tasa = (P["tasa"] + P["tasa_paso"] * circ) * P["crecimiento"] ** nciclo
        tributo = tasa * pico * ciclo
        neto = prod - mant - deuda * P["interes"] / ciclo

        jugando = not (P["bot"] == "pasivo" and t > P["parar"] * 60)
        if P["reaccion"] > 1 and int(t) % int(P["reaccion"]) != 0:
            jugando = False          # jugador lento: solo decide cada 'reaccion' segundos
        if jugando:
            reserva = tributo * min(1.0, en_ciclo / ciclo + 0.15)
            # amortizar deuda con lo que sobre de la reserva
            if deuda > 0 and agonia > reserva:
                pago = min(deuda, agonia - reserva); deuda -= pago; agonia -= pago
            tot = sum(cant)
            ce = costo_exp(circ)
            if P["bot"] != "sin_expandir" and tot >= REQ_EDIF[circ] and agonia >= ce + reserva and deuda <= 0:
                agonia -= ce
                log.append((t, f"expande al Circulo {circ + 2}" if circ < 3 else "CONQUISTA"))
                if circ >= 3:
                    return "conquista", t, circ + 1, ciclos_tot, log
                circ += 1; nciclo = 0
                continue
            ahorrando = P["bot"] != "sin_expandir" and tot >= REQ_EDIF[circ] and neto > 0 and (ce + reserva - agonia) / neto < 2.5 * ciclo
            if not ahorrando:
                for _ in range(int(P["compras"])):
                    mejor = None
                    r = max(neto, 1e-9)
                    for i in range(ULTIMO[circ]):
                        c = math.ceil(COSTO[i] * MULT ** cant[i])
                        dp = PE[i] * 2 ** niv[i] * gm - PE[i] * rel(i) * P["mant_mejora"] ** niv[i]
                        if dp > 0 and c / dp < 6 * ciclo:
                            s = c / r + c / dp
                            if mejor is None or s < mejor[0]: mejor = (s, c, "u", i)
                        if niv[i] < 15 and cant[i] >= METAS[niv[i]]:
                            c2 = math.ceil(COSTO[i] * MULT_MEJORA[niv[i]])
                            dp2 = cant[i] * PE[i] * (2 ** niv[i] * gm - rel(i) * P["mant_mejora"] ** niv[i] * (P["mant_mejora"] - 1))
                            s2 = c2 / r + c2 / dp2
                            if mejor is None or s2 < mejor[0]: mejor = (s2, c2, "m", i)
                    for k, (met, rb, mr, cb, mc) in enumerate(INFRA):
                        if infra[k] >= 10 or base <= 0: continue
                        req = rb * mr ** infra[k]
                        c3 = math.ceil(cb * mc ** infra[k])
                        if met == "edif" and tot < req: continue
                        if met == "prod" and base * gm / ritmo < req: continue
                        if met == "hist" and hist / ritmo < req: continue
                        if met == "actual" and agonia / ritmo < req: continue
                        dp3 = base * gm * 0.05 / (1 + 0.05 * sum(infra))
                        s3 = c3 / r + c3 / dp3
                        if mejor is None or s3 < mejor[0]: mejor = (s3, c3, "i", k)
                    if gen < len(GENERALES) and tot >= GENERALES[gen][0] and base > 0:
                        c4 = GENERALES[gen][1]
                        dp4 = base * gm * (GENERALES[gen][2] - 1)
                        s4 = c4 / r + c4 / dp4
                        if mejor is None or s4 < mejor[0]: mejor = (s4, c4, "g", 0)
                    if mejor is None or agonia - mejor[1] < reserva:
                        break
                    _, c, tipo, idx = mejor
                    agonia -= c
                    if tipo == "u": cant[idx] += 1
                    elif tipo == "m": niv[idx] += 1
                    elif tipo == "i": infra[idx] += 1
                    else: gen += 1
                    gm = gmult()
                    base = sum(cant[i] * PE[i] * 2 ** niv[i] for i in range(n))
                    tot = sum(cant)

        # paso de tiempo
        ingreso = prod * dt
        gasto = mant * dt
        deuda += deuda * P["interes"] / ciclo * dt
        agonia += ingreso; hist += ingreso
        if agonia >= gasto: agonia -= gasto
        else: deuda += gasto - agonia; agonia = 0.0
        t += dt; en_ciclo += dt
        if en_ciclo >= ciclo:
            en_ciclo -= ciclo; ciclos_tot += 1
            if agonia >= tributo: agonia -= tributo
            else: deuda += tributo - agonia; agonia = 0.0
            nciclo += 1
            if P["verbose"] >= 2:
                print(f"   ciclo {ciclos_tot:3d} C{circ+1} tasa={tasa:.2f} prod={prod:.3g} mant={mant:.3g} tributo={tributo:.3g} agonia={agonia:.3g} deuda={deuda:.3g} edif={sum(cant)} nivel_max={max([i+1 for i in range(n) if cant[i]>0] or [0])}")
            limite = max(P["credito"] * activos(), 0.0)
            if deuda > limite:
                if aviso:
                    log.append((t, f"BANCARROTA  deuda={deuda:.3g} limite={limite:.3g} tasa={tasa:.2f}"))
                    return "bancarrota", t, circ + 1, ciclos_tot, log
                aviso = True
            else:
                aviso = False
    return "limite", t, circ + 1, ciclos_tot, log


def main():
    res, t, circ, ciclos, log = partida()
    if P["verbose"]:
        print({k: v for k, v in P.items() if k not in ("verbose",)})
        for tt, txt in log:
            print(f"  {fmt_t(tt):>9}  {txt}")
    print(f"RESULTADO bot={P['bot']}: {res} a los {fmt_t(t)}  circulo={circ}  ciclos={ciclos}")


if __name__ == "__main__":
    main()
