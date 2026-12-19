"""Create a small SVG chart from measured baseline metrics without extra packages."""

from __future__ import annotations

import argparse
import html
import json
from pathlib import Path


def render(report_path: str | Path, output_path: str | Path) -> None:
    report = json.loads(Path(report_path).read_text(encoding="utf-8"))
    width, height = 900, 480
    left, top, chart_h, panel_w = 75, 105, 260, 355
    splits = [
        ("Spatial coordinate holdout", report["spatialCoordinateHoldout"]["nearestNeighborInverseDistance"]["metrics"]),
        ("Chronological time holdout", report["chronologicalHoldout"]["nearestNeighborInverseDistance"]["metrics"]),
    ]
    maximum = max(float(item["rmse_source_h_unit_unknown"]) for _, metrics in splits for item in metrics.values()) * 1.1
    parts = [
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
        '<rect width="100%" height="100%" fill="#f8fafc"/>',
        '<text x="450" y="34" text-anchor="middle" font-family="Arial" font-size="21" font-weight="bold" fill="#0f172a">Exploratory KNN Baseline RMSE</text>',
        '<text x="450" y="60" text-anchor="middle" font-family="Arial" font-size="12" fill="#475569">Source h unit unknown · not a validated PINN result</text>',
    ]
    colors = ["#64748b", "#0891b2", "#7c3aed"]
    for panel, (title, metrics) in enumerate(splits):
        x0 = left + panel * (panel_w + 75)
        parts.append(f'<text x="{x0 + panel_w/2}" y="88" text-anchor="middle" font-family="Arial" font-size="14" font-weight="bold" fill="#1e293b">{html.escape(title)}</text>')
        parts.append(f'<line x1="{x0}" y1="{top+chart_h}" x2="{x0+panel_w}" y2="{top+chart_h}" stroke="#64748b"/>')
        for tick in range(5):
            value = maximum * tick / 4
            y = top + chart_h - chart_h * value / maximum
            parts.append(f'<line x1="{x0}" y1="{y:.1f}" x2="{x0+panel_w}" y2="{y:.1f}" stroke="#cbd5e1" stroke-dasharray="3 4"/>')
            parts.append(f'<text x="{x0-8}" y="{y+4:.1f}" text-anchor="end" font-family="Arial" font-size="10" fill="#64748b">{value:.1f}</text>')
        for index, neighbor_count in enumerate(("1", "5", "10")):
            value = float(metrics[neighbor_count]["rmse_source_h_unit_unknown"])
            bar_h = chart_h * value / maximum
            bar_x = x0 + 44 + index * 100
            y = top + chart_h - bar_h
            parts.append(f'<rect x="{bar_x}" y="{y:.1f}" width="54" height="{bar_h:.1f}" rx="4" fill="{colors[index]}"/>')
            parts.append(f'<text x="{bar_x+27}" y="{top+chart_h+20}" text-anchor="middle" font-family="Arial" font-size="11" fill="#334155">k={neighbor_count}</text>')
            parts.append(f'<text x="{bar_x+27}" y="{y-6:.1f}" text-anchor="middle" font-family="Arial" font-size="10" fill="#334155">{value:.2f}</text>')
    parts.extend([
        '<text x="450" y="446" text-anchor="middle" font-family="Arial" font-size="11" fill="#64748b">The spatial split holds exact coordinate pairs out; nearby locations may cross splits. The time split holds future time values out.</text>',
        '</svg>',
    ])
    target = Path(output_path)
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text("\n".join(parts), encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--report", default="artifacts/baseline_evaluation.json")
    parser.add_argument("--out", default="artifacts/visualizations/baseline_rmse.svg")
    args = parser.parse_args()
    render(args.report, args.out)
    print(f"Wrote {args.out}")


if __name__ == "__main__":
    main()
