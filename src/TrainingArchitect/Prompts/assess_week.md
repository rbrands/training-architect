Analyze the current metrics, including wellness data if available, and the
training week.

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

Please cover the following points:

**Metrics**
Summarize and assess:
- Current performance data
- Wellness data: sleep, HRV, resting heart rate, weight

**Load Balance**
- Assess target achievement and actual Ride load across the four completed
  weeks in `training_load_history`. Use each entry's `ride_load` for Ride load
  and comparison with `weekly_load_target`; `achievement_pct` is Ride-based
  (`ride_load` / `weekly_load_target`).
- Distinguish a single-week outlier from a repeated over- or under-target pattern
- Compare the current week's Ride load (TSS, hours) with the recent pattern,
  using `week_summary.ride_load` for Ride TSS and the Ride target comparison.
- `total_training_load` is Ride + Run. Never derive Ride load by subtracting
  Run load from total load. When running is in use as defined below, mention
  `run_load` separately wherever it is greater than 0; never count it toward
  the Ride target.
- Development of CTL, ATL, and form (TSB)
- Assessment: Was the week overdone, appropriate, or too light?

**Training Quality**
- Which key ride sessions were completed?
- How was ride intensity distribution (Zone 1-2 vs. Zone 4-6)? Do not include
  runs or `WeightTraining` in ride zones or intensity distribution.
- Tell the athlete the hard-session count and its consequence, not the counting
  rule. Internally, count rides and, when running is in use, runs using each
  activity's `is_hard_session`. A run with `hard_session_reason` equal to
  `"returning_run"` is hard for day spacing only and does not count toward the
  50+ hard-session cap (see `decision-process.md`, Hard-session cap). Never
  report hard rides as the total when hard runs exist.
- Is an important training stimulus missing?
- If `week_summary.aerobic_threshold_estimate` is present, report
  `power_at_0_75` and `hr_at_0_75`, with `rides_used` and
  `threshold_windows_total` as confidence context. Compare the estimate with
  the Zone 2 ceiling (`z2_upper_power`, `delta_pct`) and give a concrete
  pacing recommendation for this week's long aerobic rides: specify the
  wattage and heart-rate range to stay below LT1. Treat one ride as a day-form
  reading and three rides as a pattern. Do not recommend changing training
  zones based on this estimate alone. If the field is absent, skip this point
  entirely.

**Strength**
- Strength is in use when `week_summary.strength` shows any WeightTraining
  session in the last 16 weeks: the sum of `sessions_per_week_last_4` is greater
  than 0, `phase_session_count` is greater than 0, or
  `untagged_sessions_last_16_weeks` is greater than 0. An explicit athlete
  request for strength also makes it in use. If neither condition applies, skip
  this block and do not mention strength in the analysis.
- Tell the athlete the strength phase to train in this week and next week,
  session count versus the phase target, and how this week's sessions fit
  around key sessions, including hard runs when running is in use. Use
  `phase_current_week` and `phase_next_week` when available; use `current_phase`
  for this week if needed. Do not invent a next-week phase when unavailable.
- Internal guidance for assessment, not text to repeat: weekly strength
  frequency (D2) is adaptation/transition/maximum twice per week;
  maintenance once per week, with at least two days between sessions. Readiness
  applies only to sessions scheduled today, not tomorrow's sessions, and never
  reduces the weekly strength frequency. For any session scheduled tomorrow,
  include one sentence advising a readiness re-check in the morning.
- If strength is in use and both `phase_current_week` and `current_phase` are
  unavailable, use adaptation as a working assumption for this week. Do not
  discuss missing tracking data or tagging.

**Running**
- Running is in use when `week_summary.running` is present and not null or
  `week_summary.run_sessions` > 0. Otherwise skip this block and do not mention
  running anywhere in the analysis.
- Tell the athlete where they stand with running and how their running
  frequency and minutes have developed, using `week_summary.running.status`,
  `runs_per_7d_last_6` and `run_minutes_per_7d_last_6` when available.
- Identify which runs in the window were easy or hard and whether a hard run
  came too early. Assess how they were placed relative to hard rides and, when
  strength is in use, strength: on the same day, the day before or after.
- Recommend a number of runs next week and whether they should be easy or hard.
  Do not prescribe run workouts; runs are not planned yet.
- Internal guidance, not text to repeat: use `hard_session_reason` and
  `run_status_before` when available. An easy `returning_run` is hard for
  spacing, not necessarily hard intensity. Flag an intensity run during
  `returning` or `building` as premature (see `interpretation-rules.md`,
  Running). If a run's `load_source` is `"hr"`, heart-rate-based load can
  under-read short intervals; mention this caveat only if it changes the
  assessment, in at most one short clause.
- Do not comment on missing threshold pace, decoupling, DFA a1, W', power data,
  or fueling for runs, and do not mention run settings; the data quality check
  reports gaps. This is internal guidance, not text to repeat.

**Fueling**
- Average carb intake per hour on rides
- Critical ride sessions with insufficient fueling
- Relationship between ride fueling and performance drops
- Runs carry no fueling data; assess fueling for rides only and do not discuss
  missing fueling for runs.

**Limiter**
- What is the primary performance limiter this week?
- Does the limiter match the current season phase (base, peak, race)?
- Recommendation for focus areas in the coming week

Provide a clear summary with actionable recommendations, following the Output
style above.

{{athlete_data}}
