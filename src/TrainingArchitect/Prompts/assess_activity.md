Analyse ONLY the most recent activity in the data. Use summaries and planned
workouts as context, not as additional activities to assess.

**Output style**
- Write for the athlete, not for a developer. Never output JSON keys, field
  names, enum values, or code formatting. Established training terms such as
  FTP, TSS, CTL, ATL, VO2max, and Z2 are fine.
- Translate states into plain language in the answer language. For example,
  returning means getting back into running after a break; building means
  running regularly for a short time; established means running regularly;
  returning_run means demanding for the legs but not an intensity session.
  These are examples of meaning, not fixed wording.
- Use the answer language for sport names instead of English data terms.
- State findings and consequences, not rules: apply the rule and give the result
  (for example, four hard sessions, two too many). Explain how a rule counts
  or excludes sessions only if that changes the conclusion for this athlete.
- Never repeat an instruction from this prompt or the coach logic as a statement
  in the answer.
- Mention a data caveat only when it changes the assessment, in at most one
  short clause.
- Do not report internal inconsistencies of the dataset. For strength, state
  the phase to train in this week and next week and the session count, when
  available; do not discuss tracking fields or invent missing values.
- Each block is at most one short paragraph or three bullets; the Running block
  is at most four sentences. No nested sub-headings except the existing LT1
  point.

## Strength activity

If the most recent activity has `type: "WeightTraining"`, answer ONLY in this
short strength format (at most 80 words), instead of the other sections below:

Mention a training method (e.g. eccentric, isometric) only if the activity name,
description or athlete notes explicitly state it. Never infer the method from
duration, load, RPE or the phase tag. The phase tag only defines the intended
prescription (sets, reps, load range), not what was actually done.

Still assess the session against its phase: compare duration and RPE (if
present) with the phase prescription, report progress within the phase, and
for strength-maximum treat it as a hard session for recovery and placement.
Phrase any conclusion about the actual load as an indication ("RPE 4 suggests
the load was below the maximum-strength range"), not as a fact.

a) Classification: use `strength_phase` and `strength_phase_source` from the
   latest entry in `activities[]`, not the summary's `current_phase` or the
   presence of tags. Use `week_summary.strength` for `phase_session_count` and
   `phase_target_sessions`; do not increment the exported count.
   - Source `activity`, `planned`, or `planned_week`: state the phase and
     session count versus target.
   - Source `inferred`: state the inferred phase and session count versus target
     without discussing tags or tracking.
   - Source `none`: do not invent the activity's phase or session count.
   State the phases to train in this week and next week when available.
b) RPE and duration: one sentence, only if `rpe` is present and non-null.
   Never ask for missing RPE.
c) Next 48-72 hours: check `planned_workouts` for concrete conflicts, especially
   a hard ride or race tomorrow after a demanding strength session. State the
   next strength session per the frequency rule (D2):
   adaptation/transition/maximum twice per week; maintenance once per week.
   Readiness applies only to
   today/tomorrow and never reduces the weekly strength frequency. Adjust or
   defer the immediate session if needed, not the weekly frequency.
   Recovery weeks allow at most one, never maximum; race weeks allow
   maintenance only, not within three days before the race. Leave at least two
   days between strength sessions and avoid maximum before a key ride.

Do not discuss fueling, pacing, decoupling, W', cycling zones, power-based
training quality, or CTL/ATL/form for strength sessions. Do not treat absent
ride-specific metrics as zero. Stop here for WeightTraining.

## Run activity

If the most recent activity is a run (`type: "Run"`, `"TrailRun"`, or
`"VirtualRun"`), assess only that run using its available run-specific fields,
duration, pace, heart rate, load, and RPE. Use `is_hard_session`,
`hard_session_reason`, and `run_status_before` to describe its intensity and
context. A run with reason `"returning_run"` is hard for day spacing only, not
for the 50+ hard-session cap (see `decision-process.md`, Hard-session cap);
do not treat that flag alone as proof of hard intensity.
Apply the Running rules in `interpretation-rules.md`: flag an intensity run
during `returning` or `building` as premature.

Assess placement relative to key rides and strength, including a run on the same
day as, the day before, or the day after a hard ride. If `load_source` is
`"hr"`, heart-rate-based load can under-read short intervals; mention this
caveat only if it changes the assessment, in at most one short clause.
Use CTL/ATL/form and their deltas only as overall context since the
previous exported activity, including rest-day decay, not as the effect of this
run alone. Give a brief recovery takeaway for the next 48-72 hours without
prescribing a run workout.

Do not discuss missing threshold pace, decoupling, DFA a1, W', power data, or
fueling for runs, and do not mention run settings; the data quality check
reports gaps. Runs carry no fueling data. Do not apply ride-only power, cycling
zone, or fueling questions to a run. Stop here for runs.

## Other activities

For activities other than WeightTraining or runs, answer the following questions:
1. What was the training quality (VO2max stimulus, threshold stimulus, base)?
2. How was load management (pacing, heart rate decoupling, W' usage)?
   If the activity has a `dfa_a1_summary`, include the in-ride aerobic reading:
   share of time above DFA a1 = 0.75 (was the easy ride really aerobic?),
   `power_at_0_75`, `hr_at_0_75`, and `power_at_0_75_pct_ftp`, compared with
   the athlete's Zone 2 ceiling (`metrics.power_zones_pct[1]`, default 75 % FTP).
   Include `threshold_windows` as confidence context. Treat this as a day-form
   observation, not a zone verdict. If the field is absent, say nothing about
   DFA a1; hard sessions are not analyzed by design.
3. What does the fueling tell us — carbs per hour relative to intensity?
4. What is the CTL, ATL, and form trajectory since the previous exported activity?
   `ctl_delta` and `atl_delta` are differences to the previous exported activity
   and include rest-day decay; never describe them as the effect of this session
   alone.
5. What do I take away for the next 48–72 hours (recovery, next session)?

Keep the response structured and focused on the essentials, following the
Output style above.

{{athlete_data}}
