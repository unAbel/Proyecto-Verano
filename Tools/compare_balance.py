"""Compara resultados de BalanceCampaign sobre cruces, semillas y posiciones comunes."""
import argparse
import json
from collections import Counter, defaultdict
from pathlib import Path
from statistics import mean, median


def load(directory):
    manifest = (directory / "campaign.txt").read_text().splitlines()
    settings = json.loads(manifest[3])
    matches = {}
    for path in sorted(directory.glob("*.json")):
        match = json.loads(path.read_text())
        key = match["Pair"], match["Seed"], match["Side"]
        if key in matches:
            raise ValueError(f"Resultado duplicado {key} en {directory}")
        matches[key] = match
    return manifest[0], settings, matches


def aggregate(matches):
    ticks = [match["Ticks"] for match in matches]
    summary = {
        "matches": len(matches),
        "results": dict(Counter(match["Outcome"] for match in matches)),
        "meanTicks": round(mean(ticks), 2),
        "medianTicks": median(ticks),
    }
    for slot in ("A", "B"):
        players = [match[slot] for match in matches if match[slot]["Difficulty"] != "Solo"]
        if players:
            summary[slot] = {
                key: round(mean(player[key] for player in players), 3)
                for key in players[0] if key != "Difficulty"
            }
    return summary


def compare(first, second):
    campaigns = [load(first), load(second)]
    if campaigns[0][1]["TickLimit"] != campaigns[1][1]["TickLimit"]:
        raise ValueError("Usa el mismo límite de ticks en ambas campañas.")
    common = campaigns[0][2].keys() & campaigns[1][2].keys()
    if not common:
        raise ValueError("Sin cruces y semillas comunes.")
    groups = defaultdict(list)
    for key in sorted(common):
        groups[key[0]].append(key)
    return [
        {
            "directory": str(directory),
            "rules": rules,
            "settings": settings,
            "excluded": len(matches) - len(common),
            "pairs": {
                pair: aggregate([matches[key] for key in keys]) for pair, keys in groups.items()
            },
        }
        for directory, (rules, settings, matches) in zip((first, second), campaigns)
    ]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("first", type=Path)
    parser.add_argument("second", type=Path)
    args = parser.parse_args()
    print(json.dumps(compare(args.first, args.second), indent=2))
