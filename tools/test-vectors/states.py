"""Independent reference for data/test-vectors/states.json: each state's figures that pages compute examples from.

Transcribed separately from the sources, not from data/tax/2026/states/, so a typo in a state file makes the tests fail:
- Median wages and employment: U.S. Bureau of Labor Statistics, May 2025 State Occupational Employment and Wage
  Estimates, all occupations (00-0000), read from data.bls.gov/oes for each state.
- Minimum wage in effect for 2026 pay: Florida Department of Commerce ($15.00 from September 30, 2026); Nevada
  Constitution Art. 15 Sec. 16 ($12 from July 1, 2024); South Dakota Department of Labor and Regulation ($11.85 from
  January 1, 2026); Alaska Department of Labor ($14.00 from July 1, 2026); Washington Department of Labor & Industries
  ($17.13 from January 1, 2026); the federal $7.25 elsewhere (U.S. Department
  of Labor, State Minimum Wage Laws).
- State income tax method: none for all nine (see federal.py).
Run: python tools/test-vectors/states.py > data/test-vectors/states.json
"""
import json

STATES = {
    # code: (method, median annual, median hourly, employment, minimum wage per hour)
    "AK": ("none", 61000, 29.33, 325570, 14.00),
    "FL": ("none", 47880, 23.02, 9929860, 15.00),
    "NH": ("none", 55880, 26.87, 683290, 7.25),
    "NV": ("none", 47660, 22.91, 1551540, 12.00),
    "SD": ("none", 47080, 22.63, 457380, 11.85),
    "TN": ("none", 47380, 22.78, 3278760, 7.25),
    "TX": ("none", 48620, 23.38, 14071160, 7.25),
    "WA": ("none", 62990, 30.28, 3550970, 17.13),
    "WY": ("none", 50270, 24.17, 280740, 7.25),
}


def main():
    out = {code: {"method": m, "medianAnnual": a, "medianHourly": h, "employment": e, "minimumWage": w}
           for code, (m, a, h, e, w) in STATES.items()}
    print(json.dumps({"states": out}, indent=2))


if __name__ == "__main__":
    main()
