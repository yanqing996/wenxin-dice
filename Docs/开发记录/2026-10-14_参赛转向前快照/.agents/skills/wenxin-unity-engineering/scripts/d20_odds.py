"""Exact uniform d20 odds; read-only design helper, not the game's DiceSystem."""
import argparse
import csv
import itertools
import json
from pathlib import Path


def probability(dc, modifier=0, advantage=False, disadvantage=False, natural_attack=False):
    two = bool(advantage) != bool(disadvantage)
    outcomes = itertools.product(range(1, 21), repeat=2 if two else 1)
    wins = total = 0
    for values in outcomes:
        roll = (max(values) if advantage else min(values)) if two else values[0]
        passed = roll + modifier >= dc
        if natural_attack:
            if roll == 1: passed = False
            elif roll == 20: passed = True
        wins += int(passed)
        total += 1
    return wins / total


def self_test():
    assert probability(12, 2) == .55
    assert probability(12, 2, True) == .7975
    assert probability(12, 2, False, True) == .3025
    assert probability(12, 2, True, True) == .55
    assert probability(100, 0) == 0
    assert probability(-100, 0) == 1
    assert probability(100, 0, natural_attack=True) == .05
    assert probability(-100, 0, natural_attack=True) == .95
    assert probability(100, 0, True, natural_attack=True) == .0975
    for modifier in range(-5, 11):
        previous = 1.0
        for dc in range(0, 32):
            normal = probability(dc, modifier)
            threshold = dc - modifier
            expected = max(0, min(20, 21-threshold)) / 20
            assert normal == expected
            assert normal <= previous
            assert probability(dc, modifier, True) >= normal >= probability(dc, modifier, False, True)
            assert abs(probability(dc, modifier, True) - (1-(1-normal)**2)) < 1e-12
            assert abs(probability(dc, modifier, False, True) - normal**2) < 1e-12
            previous = normal
    print('PASS: exact threshold, advantage/disadvantage, cancellation, attack boundaries and monotonicity')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dc', type=int, default=12)
    parser.add_argument('--modifier', type=int, default=2)
    parser.add_argument('--advantage', action='store_true')
    parser.add_argument('--disadvantage', action='store_true')
    parser.add_argument('--natural-attack', action='store_true', help='Explicit attack-only natural 1/20; default ability check has no override')
    parser.add_argument('--table', action='store_true', help='Compare modifiers 0..6 and DC 8..20')
    parser.add_argument('--csv', type=Path, help='Write comparison table only to this explicit path')
    parser.add_argument('--self-test', action='store_true')
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return
    if args.csv and not args.table:
        parser.error('--csv requires --table')
    if args.table:
        rows = []
        for dc in range(8,21):
            for modifier in range(7):
                rows.append({'dc':dc,'modifier':modifier,'normal':probability(dc,modifier,natural_attack=args.natural_attack),'advantage':probability(dc,modifier,True,natural_attack=args.natural_attack),'disadvantage':probability(dc,modifier,False,True,natural_attack=args.natural_attack)})
        if args.csv:
            args.csv.parent.mkdir(parents=True,exist_ok=True)
            with args.csv.open('w',encoding='utf-8-sig',newline='') as handle:
                writer=csv.DictWriter(handle,fieldnames=list(rows[0]));writer.writeheader();writer.writerows(rows)
            print(str(args.csv.resolve()))
        else:
            print(json.dumps(rows,indent=2))
        return
    p=probability(args.dc,args.modifier,args.advantage,args.disadvantage,args.natural_attack)
    print(json.dumps({'dc':args.dc,'modifier':args.modifier,'advantage':args.advantage,'disadvantage':args.disadvantage,'natural_attack':args.natural_attack,'success':p,'failure':1-p,'assumption':'independent uniform d20; no hidden stabilization, rerolls, opposed rolls or eligibility gates'},ensure_ascii=False,indent=2))


if __name__ == '__main__':
    main()
