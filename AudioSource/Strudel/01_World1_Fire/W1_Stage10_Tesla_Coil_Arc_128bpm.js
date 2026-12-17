setcps(128/60/4)
const flow = slider(2050, 320, 6600)

// 1. Charged Coil Bass (16-Bar Progressive Arc: Spark Intro -> Tight Groove -> Chorus Lift -> Surge)
$: note(`<
  [b1 ~ ~ b2 ~ ~ a1 ~] [b1 ~ ~ b2 ~ ~ f#1 ~] [g1 ~ ~ g2 ~ ~ a1 ~] [f#1 ~ ~ f#2 a1 f#1 b1 ~]
  [b1 b2 ~ b1 ~ b1 d2 c#2] [a1 a2 ~ a1 ~ a1 c#2 b1] [g1 g2 ~ g1 ~ g1 b1 a1] [f#1 f#2 ~ f#1 a1 f#1 a#1 c#2]
  [d2 d2 d3 d2]*4 [a1 a1 a2 a1]*4 [e1 e1 e2 e1]*4 [b1 b1 b2 b1 a1 a1 a2 a1]*2
  [g1 g2 g1 g2]*4 [a1 a2 a1 a2]*4 [b1 b2 d2 b2]*4 [f#1 f#2 g1 g2 a1 a2 a#1 c#2]*2
>`).s("sawtooth").lpf(flow).lpq(6.5).distort(0.55)
  .decay(0.11).sustain(0.16).gain(0.7).orbit(2)

// 2. Drive: Snappy High-Voltage Beat with Short-Circuit Stutter Fills
$: s(`<
  [bd ~ ~ ~ bd ~ ~ ~] [bd ~ ~ bd ~ ~ ~ ~] [bd ~ ~ bd ~ ~ bd ~] [bd*4]
  [bd*4] [bd ~ bd*2 bd ~ ~ bd ~] [bd*4] [bd bd bd*2 bd*2]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd ~ bd*2 bd ~ bd ~ bd] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.24).gain(1.12).duck("2").duckdepth(0.82).duckattack(0.1)

$: s(`<
  [~ ~ rim ~] [~ ~ rim*2 ~] [~ [sd,cp] ~ rim] [~ [sd,cp] rim*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).crush(6).room(0.4).gain(0.84)

// 3. Tesla Coil Arpeggio (Bouncing electric arcs pan rapidly L <-> R)
$: note(`<
  [b3 f#4 d5 f#4]*2 [a3 e4 c#5 e4]*2 [g3 d4 b4 d4]*2 [f#3 c#4 a#4 c#4]*2
  [b4 f#4 d4 b3]*4 [a4 e4 c#4 a3]*4 [g4 d4 b3 g3]*4 [f#4 c#4 a#3 f#3]*4
  [d4 f#4 a4 d5]*2 [c#4 e4 a4 c#5]*2 [e4 g4 b4 e5]*2 [d4 f#4 b4 d5 c#4 e4 a4 c#5]
  [g4 b4 d5 g5]*4 [a4 c#5 e5 a5]*4 [b4 d5 f#5 b5]*4 [a#4 c#5 f#5 a#5]*4
>`).s("triangle").lpf(flow).lpq(5.5).crush(7).decay(0.09).sustain(0)
  .delay(0.38).delaytime(0.1875).delayfeedback(0.46).pan(sine.slow(2)).gain(0.4).orbit(2)

// 4. Electrified Hero Lead (Sharp resonant cutting melody in Bars 5–16)
$: note(`<
  [~] [~] [~] [~ ~ f#5 e5]
  [d5 ~ ~ b4 ~ d5 ~ f#5] [e5 ~ ~ c#5 ~ a4 ~ ~] [b4 ~ d5 g5 ~ f#5 ~ e5] [c#5 ~ ~ ~ ~ ~ ~ ~]
  [f#5 ~ ~ a5 ~ f#5 ~ d5] [e5 ~ ~ a5 ~ e5 ~ c#5] [g5 ~ ~ b5 ~ a5 ~ g5] [f#5 ~ ~ ~ e5 ~ ~ ~]
  [b5 ~ ~ g5 ~ d5 ~ b4] [c#6 ~ ~ a5 ~ e5 ~ c#5] [d6 ~ ~ b5 ~ f#5 ~ b5] [c#6 ~ ~ ~ a#5 ~ f#5 ~]
>`).s("supersaw").lpf(flow).lpq(4.5).distort(0.3)
  .attack(0.012).decay(0.28).sustain(0.18).release(0.45)
  .delay(0.4).delaytime(0.375).room(0.55).gain(0.42).orbit(2)

// 5. Crackling Arc Hats
$: s("[hh hh oh hh]*4").hpf(5000).crush(6).gain(0.24)
