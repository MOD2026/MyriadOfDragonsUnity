"""CC12 2026-10-15: checks a proposed Castle prerequisite rotation for deadlocks against the REAL gates.
Gates read from PlayerEmpireData.MinimumCastleForGateLevel / MinimumCastleForBarracksLevel (copied below).
Usage: python tools/interlock_check.py   (edit ROT / STORAGE_ACCESS to test a proposal)"""
ROT = ['Barracks', 'Storage', 'TG', 'Quarry', 'Gate', 'Academy', 'Embassy', 'Tree', 'Prison']  # Castle target N needs ROT[(N-2)%9] at N-1
STORAGE_ACCESS = 3   # Castle level that unlocks Storage access (D313 says 3)
GATE_MIN = {1: 1, 3: 5, 6: 10, 9: 15, 12: 20, 15: 22, 18: 24, 21: 26, 24: 28, 27: 30, 30: 30}
BAR_MIN = {1: 1, 5: 3, 10: 7, 15: 12, 20: 18, 25: 24, 30: 30}
def ms(t, x): return max([c for k, c in t.items() if k <= x] or [0])
TABLE = {2:'Academy',3:'Quarry',4:'Storage',5:'Embassy',6:'Barracks',7:'Academy',8:'Quarry',9:'Storage',10:'Embassy',11:'Barracks',12:'TG',13:'Tree',14:'Prison',15:'Academy',16:'Barracks',17:'Quarry',18:'Storage',19:'Embassy',20:'TG',21:'Tree',22:'Prison',23:'Academy',24:'Quarry',25:'Storage',26:'Embassy',27:'TG',28:'Tree',29:'Prison',30:'Academy'}  # BS-43b table (default); set None to use the ROT rotation
def need(n): return TABLE[n] if TABLE else ROT[(n - 2) % 9]
def run():
    lv = {b: 0 for b in ROT}
    for b in ('Barracks', 'Gate', 'Academy', 'Embassy'): lv[b] = 1
    lv['Castle'] = 1
    ch = True
    while ch:
        ch = False
        for b in ROT:
            while lv[b] < 30:
                t = lv[b] + 1; c = lv['Castle']
                if b == 'Gate' and ms(GATE_MIN, t) > c: break
                if b == 'Barracks' and ms(BAR_MIN, t) > c: break
                if b not in ('Gate', 'Barracks') and t > c: break
                if b == 'Storage' and c < STORAGE_ACCESS: break
                if b == 'Quarry' and c < 2: break
                if b == 'TG' and lv['Barracks'] < 5: break
                if b == 'Prison' and lv['Gate'] < 3: break
                lv[b] = t; ch = True
        n = lv['Castle'] + 1
        if n <= 30 and lv[need(n)] >= n - 1: lv['Castle'] = n; ch = True
    return lv
if __name__ == '__main__':
    lv = run(); n = lv['Castle'] + 1
    print('max Castle reachable:', lv['Castle'])
    print('OK, no deadlock' if n > 30 else 'DEADLOCK at Castle %d: needs %s %d, can reach only %d' % (n, need(n), n - 1, lv[need(n)]))
