setcps(120/60/4)
const flow = slider(1750, 300, 6200)

// 1. Snappy Staccato Voltage Bass (B Minor 8-Bar — razor decay, funk-electro syncopation)
$: note(`<
  [b1 ~ b2 ~ b1 a1 b1 ~] [~ b1 d2 ~ a1 ~ f#1 ~]
  [g1 ~ g2 ~ g1 f#1 g1 ~] [a1 ~ a2 ~ f#1 ~ a1 ~]
  [b1 ~ b2 ~ b1 d2 c#2 b1] [e1 ~ e2 ~ g1 ~ f#1 e1]
  [g1 ~ g2 ~ f#1 ~ e1 d1] [f#1 ~ f#2 ~ a1 f#1 b1 ~]
>`).s("sawtooth").lpf(flow).lpq(6.5).distort(0.45)
  .decay(0.11).sustain(0.08).gain(0.7).orbit(2)

// 2. Drive: Snappy 4-on-floor kick + crisp electric rim/clap snap
$: s("<[bd*4] [bd*4] [bd*4] [bd ~ bd*2 ~ bd ~ bd ~] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>")
  .distort(0.2).gain(1.08).duck("2").duckdepth(0.8).duckattack(0.1)
$: s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,rim]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]]>").crush(7).room(0.36).gain(0.8)

// 3. Gate / Checkpoint Layer: Crisp Staccato Spark-Pluck Chords (short-circuit bounces)
$: note(`<
  [[b3,d4,f#4,a4] ~ ~ [b3,d4,f#4] ~ ~ [a3,c#4,e4] ~]
  [~ ~ [b3,d4,f#4] ~ ~ [f#3,a3,c#4] ~ ~]
  [[g3,b3,d4,f#4] ~ ~ [g3,b3,d4] ~ ~ [a3,c#4,e4] ~]
  [[f#3,a#3,c#4] ~ ~ [f#3,a#3,c#4] ~ [a3,c#4,e4] ~ ~]
>`).s("supersaw").lpf(flow).lpq(4.5).distort(0.25)
  .decay(0.13).sustain(0.04).delay(0.32).delaytime(0.25).room(0.4).pan(sine.slow(3)).gain(0.42).orbit(2)

// 4. High-Voltage Spark Ticks (Crackle hats + panning arc zaps)
$: note("<[b4 ~ f#5 ~ d5 ~ b5 ~] [a4 ~ e5 ~ c#5 ~ a5 ~] [g4 ~ d5 ~ b4 ~ g5 ~] [f#4 ~ c#5 ~ a#4 ~ f#5 ~]>")
  .s("triangle").lpf(flow).lpq(5).crush(6).decay(0.08).sustain(0)
  .delay(0.38).delaytime(0.1875).pan(sine.slow(2)).gain(0.36).orbit(2)
$: s("[hh hh rim hh]*4").hpf(4800).crush(6).gain(0.24)
