"""Independent reference for data/test-vectors/time-card.json (the time card calculator).

Written from the Code of Federal Regulations and the U.S. Department of Labor, not from the C# or JS code or from
data/tax/2026/. Exact fractions.

- 29 CFR 778.105: "An employee's workweek is a fixed and regularly recurring period of 168 hours—seven consecutive
  24-hour periods." So a time card week is 7 days; the calculator takes one week or two.
- 29 CFR 778.104: "The Act takes a single workweek as its standard and does not permit averaging of hours over 2 or
  more weeks. Thus, if an employee works 30 hours one week and 50 hours the next, he must receive overtime compensation
  for the overtime hours worked beyond the applicable maximum in the second week". Overtime is figured week by week.
- DOL "Overtime Pay": overtime for "hours worked over 40 in a workweek at a rate not less than time and one-half their
  regular rates of pay."
- 29 CFR 785.48(b): employers may record "starting time and stopping time to the nearest 5 minutes, or to the nearest
  one-tenth or quarter of an hour" (5, 6 or 15 minutes). The regulation doesn't say which way an exact midpoint goes
  (possible only for tenths, at 3 minutes past); this reference rounds it up, half up, the site's one rounding rule.
  Rounding applies to the starting and stopping times, not to the break.
- 29 CFR 785.19(a): "Ordinarily 30 minutes or more is long enough for a bona fide meal period." 29 CFR 785.18: rest
  periods "running from 5 minutes to about 20 minutes ... must be counted as hours worked." A worked day with an unpaid
  break of more than 0 and under 30 minutes is flagged (shortBreak) so the page can say so; it is still subtracted as
  entered.

Each day has a clock-in and clock-out time ("HH:MM", 24-hour, as an HTML time input sends it, seconds ignored) and
unpaid break minutes:
- A day counts only with both times valid (hour 0-23, minute 0-59). With exactly one valid time it's "incomplete".
- A clock-out earlier than the clock-in ran past midnight: add 24 hours to the clock-out ("overnight").
  Equal times give zero hours.
- With rounding, each time (as minutes from the day's midnight, the clock-out plus 1440 if overnight) is rounded half up
  to the nearest multiple of the increment. Any other rounding value means no rounding.
- Minutes worked = max(0, rounded out - rounded in - break). Blank, negative or non-numeric breaks count as zero.
- Weeks: "2" means two weeks (days 1-14), anything else one week (days 1-7); missing days are blank, extra ignored.
- Each week's overtime minutes = max(0, its minutes - 40 x 60). Hours = minutes / 60.
- Overtime rate = rate x 1.5, not rounded. Overtime pay = rate x 1.5 x overtime hours, to the cent; total pay =
  rate x regular hours + the unrounded overtime pay, to the cent; regular pay = total - overtime pay.

The trace ("Show the math") lists every step as {id, amount, source}, like the other calculators'.

main() checks the one worked example in the sources: 29 CFR 778.104's 30 hours one week and 50 the next must give
10 overtime hours (and averaging would have given none).

Run: python tools/test-vectors/time_card.py > data/test-vectors/time-card.json
"""
import json
import re
from fractions import Fraction as F

WEEK_DAYS = 7                          # 29 CFR 778.105: seven consecutive 24-hour periods
OVERTIME_AFTER_MINUTES = 40 * 60       # DOL, Overtime Pay: over 40 hours in a workweek
OVERTIME_MULTIPLIER = F(3, 2)          # DOL, Overtime Pay: time and one-half
ROUNDING = {5: 5, 6: 6, 15: 15}        # 29 CFR 785.48(b): 5 minutes, a tenth of an hour, a quarter of an hour
MEAL_MINUTES = 30                      # 29 CFR 785.19(a): ordinarily 30 minutes or more
DAY_MINUTES = 24 * 60

CLOCK = re.compile(r"^(\d{1,2}):(\d{2})(?::\d{2})?$")


def half_up(x, places=0):
    q = F(10) ** places
    return F(int(x * q + F(1, 2)), q) if x >= 0 else -half_up(-x, places)


def num(v):
    try:
        v = F(str(v))
    except (TypeError, ValueError, ZeroDivisionError):
        return F(0)
    return v if v > 0 else F(0)


def clock(s):
    """Minutes after midnight, or None."""
    m = CLOCK.match(str(s or "").strip())
    if not m:
        return None
    h, mi = int(m.group(1)), int(m.group(2))
    return h * 60 + mi if h <= 23 and mi <= 59 else None


def step(id_, amount, source=None):
    return {"id": id_, "amount": float(round(F(amount), 6)), "source": source}


def day_result(d, increment):
    t_in, t_out = clock(d.get("in")), clock(d.get("out"))
    brk = num(d.get("break"))
    if t_in is None or t_out is None:
        return {"worked": False, "incomplete": (t_in is None) != (t_out is None), "overnight": False,
                "inMinutes": None, "outMinutes": None, "minutes": 0.0, "shortBreak": False}
    overnight = t_out < t_in
    out = t_out + DAY_MINUTES if overnight else t_out
    if increment:
        t_in = half_up(F(t_in, increment)) * increment
        out = half_up(F(out, increment)) * increment
    minutes = max(F(0), F(out) - F(t_in) - brk)
    return {"worked": True, "incomplete": False, "overnight": overnight,
            "inMinutes": float(t_in), "outMinutes": float(out), "minutes": float(minutes),
            "shortBreak": 0 < brk < MEAL_MINUTES,
            "_minutes": minutes}


def expected(c):
    rate = num(c.get("rate"))
    increment = ROUNDING.get(int(c["round"])) if str(c.get("round", "")).isdigit() else None
    weeks = 2 if str(c.get("weeks", "")).strip() == "2" else 1
    raw = list(c.get("days", []))[: weeks * WEEK_DAYS]
    raw += [{}] * (weeks * WEEK_DAYS - len(raw))
    days = [day_result(d, increment) for d in raw]
    week_minutes = [sum((d.get("_minutes", F(0)) for d in days[w * WEEK_DAYS:(w + 1) * WEEK_DAYS]), F(0))
                    for w in range(weeks)]
    total = sum(week_minutes, F(0))
    overtime_minutes = sum((max(F(0), m - OVERTIME_AFTER_MINUTES) for m in week_minutes), F(0))
    hours = total / 60
    overtime_hours = overtime_minutes / 60
    regular_hours = hours - overtime_hours
    overtime_rate = rate * OVERTIME_MULTIPLIER
    overtime_exact = overtime_rate * overtime_hours
    total_pay = half_up(rate * regular_hours + overtime_exact, 2)
    overtime_pay = half_up(overtime_exact, 2)
    regular_pay = total_pay - overtime_pay
    for d in days:
        d.pop("_minutes", None)
    trace = [
        step("timecard.hoursWorked", hours),
        step("timecard.overtimeHours", overtime_hours, "dol-overtime"),
        step("timecard.regularHours", regular_hours),
        step("timecard.overtimeRate", overtime_rate, "dol-overtime"),
        step("timecard.regularPay", regular_pay),
        step("timecard.overtimePay", overtime_pay, "dol-overtime"),
        step("timecard.totalPay", total_pay),
    ]
    return {
        "weeks": weeks, "roundMinutes": increment or 0, "days": days,
        "weekMinutes": [float(m) for m in week_minutes], "totalMinutes": float(total),
        "hoursWorked": float(round(hours, 9)), "regularHours": float(round(regular_hours, 9)),
        "overtimeHours": float(round(overtime_hours, 9)), "overtimeRate": float(round(overtime_rate, 6)),
        "regularPay": float(regular_pay), "overtimePay": float(overtime_pay), "totalPay": float(total_pay),
        "trace": trace,
    }


def day(t_in="", t_out="", brk=""):
    return {"in": t_in, "out": t_out, "break": brk}


OFF = day()
NINE_TO_FIVE_THIRTY = day("09:00", "17:30", "30")


def case(rate, days, round_="0", weeks="1"):
    return {"rate": rate, "round": round_, "weeks": weeks, "days": days}


CASES = [
    ("Five 9:00 to 5:30 days with a 30-minute lunch, $20/hour",
     case("20", [OFF] + [NINE_TO_FIVE_THIRTY] * 5 + [OFF])),
    ("Overtime: four 7:00 to 5:30 days and a 7:00 to 3:30 day, 30-minute lunch, $25/hour",
     case("25", [OFF] + [day("07:00", "17:30", "30")] * 4 + [day("07:00", "15:30", "30"), OFF])),
    ("Night shift: five 10:00 PM to 6:30 AM shifts with a 30-minute break, $18/hour",
     case("18", [day("22:00", "06:30", "30")] * 5 + [OFF, OFF])),
    ("Nearest 15 minutes: 8:07 rounds down and 4:53 PM rounds up, 8:08 rounds up",
     case("20", [OFF, day("08:07", "16:53", "30"), day("08:08", "16:52", "30")], round_="15")),
    ("Nearest tenth of an hour: 8:03 is a midpoint and rounds up, 4:57 PM rounds up",
     case("20", [OFF, day("08:03", "16:57")], round_="6")),
    ("Nearest 5 minutes: 8:02 rounds down, 4:03 PM rounds up",
     case("20", [OFF, day("08:02", "16:03", "45")], round_="5")),
    ("Nearest 15 minutes past midnight: an 11:58 PM clock-in rounds to midnight",
     case("20", [day("23:58", "06:00", "30")], round_="15")),
    ("29 CFR 778.104: 30 hours one week and 50 the next, $10/hour",
     case("10", [OFF] + [day("08:00", "14:00")] * 5 + [OFF]
          + [OFF] + [day("07:00", "17:00")] * 5 + [OFF], weeks="2")),
    ("Two weeks of 44 hours each, $15/hour",
     case("15", ([OFF] + [day("08:00", "17:00", "60")] * 4 + [day("08:00", "17:00", "60"), day("08:00", "12:00")]) * 2,
          weeks="2")),
    ("Quarter-hour times over 40 hours at $22.37/hour",
     case("22.37", [day("06:45", "15:15", "30"), day("06:45", "17:00", "30"), day("06:45", "17:00", "30"),
                    day("06:45", "17:00", "30"), day("06:45", "17:00", "30"), day("07:00", "11:30"), OFF])),
    ("Hours only, no rate", case("", [OFF] + [day("08:30", "17:15", "45")] * 5 + [OFF])),
    ("Short 15-minute break, $20/hour", case("20", [OFF, day("09:00", "13:30", "15")])),
    ("A day with only a clock-in isn't counted", case("20", [OFF, day("09:00", ""), NINE_TO_FIVE_THIRTY])),
    ("A break longer than the shift gives zero hours", case("20", [OFF, day("09:00", "10:00", "90")])),
    ("Clock-out equal to clock-in gives zero hours", case("20", [OFF, day("09:00", "09:00")])),
    ("Seconds are ignored and single-digit hours accepted", case("20", [OFF, day("9:00:45", "17:30:10", "30")])),
    ("Invalid times and a negative break count as blank and zero",
     case("20", [day("25:00", "17:00"), day("09:60", "17:00"), day("abc", "17:00"), day("09:00", "17:00", "-10")])),
    ("A rounding value the regulation doesn't list means no rounding",
     case("20", [OFF, day("08:07", "16:53")], round_="10")),
    ("Week 2 days are ignored with one week", case("20", [OFF] * 7 + [NINE_TO_FIVE_THIRTY] * 5)),
    ("Nothing entered", case("", [])),
]

GOLDEN = {  # from the source's own worked example
    "29 CFR 778.104: 30 hours one week and 50 the next, $10/hour": {"weekMinutes": [1800.0, 3000.0], "overtimeHours": 10},
}


def main():
    out = []
    for name, c in CASES:
        e = expected(c)
        for key, want in GOLDEN.get(name, {}).items():
            assert e[key] == want, f"{name}: {key} {e[key]}, the source says {want}"
        out.append({"name": name, "input": c, "expected": e})
    print(json.dumps({"tolerance": 0.005, "cases": out}, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
