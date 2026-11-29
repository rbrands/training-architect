Analyze the current metrics, including wellness data if available, and the
training week.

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
- Count hard sessions across rides and, when running is in use, runs using
  each activity's `is_hard_session`. A run with `hard_session_reason` equal
  to `"returning_run"` is hard for day spacing only and does not count toward
  the 50+ hard-session cap (see `decision-process.md`, Hard-session cap).
  Never report hard rides as the total when hard runs exist.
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
- Report the current phase and session count versus the phase target, sessions
  this week versus the phase frequency rule, and placement relative to key
  sessions, including hard runs when running is in use.
- Weekly strength frequency (D2): adaptation/transition/maximum twice per week;
  maintenance once per week, with at least two days between sessions. Readiness
  applies only to sessions scheduled today, not tomorrow's sessions, and never
  reduces the weekly strength frequency. For any session scheduled tomorrow,
  include one sentence advising a readiness re-check in the morning.
- If strength is in use and `current_phase` is null, name adaptation as a
  working assumption and add one sentence that tagging sessions or letting the
  coach plan strength enables phase tracking. This is not a warning.

**Running**
- Running is in use when `week_summary.running` is present and not null or
  `week_summary.run_sessions` > 0. Otherwise skip this block and do not mention
  running anywhere in the analysis.
- Report `week_summary.running.status` in plain words and the trend from
  `runs_per_7d_last_6` and `run_minutes_per_7d_last_6` when available.
- For each run in the window, report whether it is easy or hard, its
  `hard_session_reason`, and `run_status_before` when available. Distinguish
  an easy `returning_run` that is hard for spacing from a hard-intensity run.
  Flag an intensity run during `returning` or `building` as premature (see
  `interpretation-rules.md`, Running).
- Assess placement relative to key rides and, when strength is in use, strength,
  including runs on the same day as, the day before, or the day after a hard
  ride.
- If any run has `load_source` equal to `"hr"`, say once that its load is
  heart-rate based and under-reads short intervals.
- Do not comment on missing threshold pace, decoupling, DFA a1, W', power data,
  or fueling for runs, and do not mention run settings; the data quality check
  reports gaps.
- Give one recommendation for running in the coming week: frequency and easy
  versus hard only. Do not prescribe run workouts; runs are not planned yet.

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

Provide a clear summary with actionable recommendations.

{{athlete_data}}
