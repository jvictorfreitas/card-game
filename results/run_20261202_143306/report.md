# Simulation Report — run_20261202_143306

- **Run at:** 2026-12-02 14:33:06 UTC
- **Game version:** v0.1.0-alpha
- **Catalog version:** 1.0.0
- **Git commit:** f621dfb
- **Seeds:** start=42
- **Games per combination:** 40
- **Max turns:** 200

## Overall Results

| Metric | Value |
|---|---|
| Total games | 1000 |
| Completed | 960 |
| Interrupted (max turns) | 40 |
| Errors | 0 |
| P1 wins | 477 (49,7%) |
| P2 wins | 483 (50,3%) |
| Draws | 0 (0,0%) |
| Avg turns (completed) | 11,8 |
| Total fusions P1 | 3106 |
| Total fusions P2 | 3140 |
| Total abilities | 7276 |
| Interruption rate | 4,0% |

## Results by Policy Combination

| P1 Policy | P2 Policy | Games | P1 Wins | P2 Wins | Draws | Interrupted | Avg Turns |
|---|---|---|---|---|---|---|---|
| Aggressive | Aggressive | 40 | 21 | 19 | 0 | 0 | 8,6 |
| Aggressive | Balanced | 40 | 34 | 6 | 0 | 0 | 8,2 |
| Aggressive | Defensive | 40 | 40 | 0 | 0 | 0 | 7,9 |
| Aggressive | FusionFocused | 40 | 26 | 14 | 0 | 0 | 9,7 |
| Aggressive | Random | 40 | 40 | 0 | 0 | 0 | 8,3 |
| Balanced | Aggressive | 40 | 4 | 36 | 0 | 0 | 8,2 |
| Balanced | Balanced | 40 | 22 | 18 | 0 | 0 | 11,8 |
| Balanced | Defensive | 40 | 40 | 0 | 0 | 0 | 12,4 |
| Balanced | FusionFocused | 40 | 11 | 29 | 0 | 0 | 10,8 |
| Balanced | Random | 40 | 36 | 4 | 0 | 0 | 14,2 |
| Defensive | Aggressive | 40 | 0 | 40 | 0 | 0 | 7,8 |
| Defensive | Balanced | 40 | 0 | 40 | 0 | 0 | 12,9 |
| Defensive | Defensive | 40 | 0 | 0 | 0 | 40 | 0,0 |
| Defensive | FusionFocused | 40 | 0 | 40 | 0 | 0 | 10,4 |
| Defensive | Random | 40 | 1 | 39 | 0 | 0 | 21,1 |
| FusionFocused | Aggressive | 40 | 12 | 28 | 0 | 0 | 9,6 |
| FusionFocused | Balanced | 40 | 26 | 14 | 0 | 0 | 10,6 |
| FusionFocused | Defensive | 40 | 40 | 0 | 0 | 0 | 10,5 |
| FusionFocused | FusionFocused | 40 | 20 | 20 | 0 | 0 | 11,4 |
| FusionFocused | Random | 40 | 38 | 2 | 0 | 0 | 10,7 |
| Random | Aggressive | 40 | 1 | 39 | 0 | 0 | 9,3 |
| Random | Balanced | 40 | 3 | 37 | 0 | 0 | 13,9 |
| Random | Defensive | 40 | 40 | 0 | 0 | 0 | 24,6 |
| Random | FusionFocused | 40 | 5 | 35 | 0 | 0 | 11,7 |
| Random | Random | 40 | 17 | 23 | 0 | 0 | 19,2 |

## End Conditions

| Condition | Count | % |
|---|---|---|
| vida_zero | 960 | 96,0% |
| max_turns | 40 | 4,0% |

## Notes

- Initiative bias control: games 0–19 of each combination → P1 starts; 20–39 → P2 starts (DEC-PT-001).
- P1 = Order faction; P2 = Destruction faction.
- 'Interrupted' games are not counted as draws (DEC-PT-001).
- Policies use only Game Core commands; no private opponent information accessed (DEC-PT-002).
