setcps(138/60/4)
const flow = slider(2200, 320, 6800)

// 1. Polymorphic Virus Bass (Hyper bouncy octave-glitch G Minor 16-Bar)
$: note(`<
  [g1 ~ g2 g1 ~ bb1 a1 g1] [f1 ~ f2 f1 ~ a1 g1 f1] [eb1 ~ eb2 eb1 ~ g1 f1 eb1] [d1 ~ d2 d1 f#1 a1 c2 d2]
  [g1 g2]*8 [f1 f2]*8 [eb1 eb2]*8 [d1 d2 f#1 d2 a1 d2 c2 d2]*2
  [bb1 bb2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2 f1 f2]*4
  [eb1 eb2 eb1 eb2]*4 [f1 f2 f1 f2]*4 [g1 g2 bb1 g2]*4 [d1 d2 eb1 eb2 f#1 f#2 a1 d2]*2
>`).s("sawtooth").lpf(flow).lpq(7.5).distort(0.55)
  .decay(0.11).sustain(0.2).gain(0.68).orbit(2)

// 2. Drive: Frantic Spam-Click Club Beat
$: s(`<
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]
  [bd*4] [bd ~ bd*2 bd ~ bd ~ bd] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.26).gain(1.1).duck("2").duckdepth(0.8).duckattack(0.09)

$: s(`<
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ rim*2] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).crush(6).room(0.38).gain(0.82)

// 3. Spam-Window Popup Arps (Bouncing wildly L/R like multiplying pop-up alerts!)
$: note(`<
  [g4 bb4 d5 g5]*2 [f4 a4 c5 f5]*2 [eb4 g4 bb4 eb5]*2 [d4 f#4 a4 d5]*2
  [g5 d5 bb4 g4]*4 [f5 c5 a4 f4]*4 [eb5 bb4 g4 eb4]*4 [d5 a4 f#4 d4]*4
  [bb4 d5 f5 bb5]*2 [a4 c5 f5 a5]*2 [g4 c5 eb5 g5]*2 [g4 bb4 d5 g5 f4 a4 c5 f5]
  [eb5 g5 bb5 eb6]*2 [f5 a5 c6 f6]*2 [g5 bb5 d6 g6]*2 [f#5 d5 a4 f#4 a4 d5 f#5 a5]
>`).s("triangle").lpf(flow).lpq(5).crush(6).decay(0.09).sustain(0)
  .delay(0.42).delaytime(0.1875).delayfeedback(0.52).pan(sine.slow(1.5)).gain(0.4).orbit(2)

// 4. Deceptive Catchy Virus Lead Hook (Sweet arcade melody turning glitch-manic!)
$: note(`<
  [g5 ~ d5 ~ bb4 ~ d5 ~] [f5 ~ c5 ~ a4 ~ ~ ~] [eb5 ~ bb4 ~ g4 ~ bb4 ~] [d5 ~ ~ ~ f#4 ~ a4 ~]
  [g5 ~ bb5 ~ a5 ~ g5 ~] [f5 ~ a5 ~ g5 ~ f5 ~] [eb5 ~ g5 ~ f5 ~ eb5 ~] [d5 ~ ~ ~ ~ ~ ~ ~]
  [bb5 ~ ~ f5 ~ d5 ~ bb4] [c6 ~ ~ a5 ~ f5 ~ ~] [g5 ~ ~ eb5 ~ c5 ~ g5] [d5 ~ ~ ~ f5 ~ ~ ~]
  [eb5 ~ g5 bb5 ~ g5 eb5 ~] [f5 ~ a5 c6 ~ a5 f5 ~] [g5 ~ bb5 d6 ~ bb5 g5 ~] [f#5 ~ ~ ~ d5 ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(4.5).distort(0.26)
  .decay(0.2).sustain(0.14).delay(0.35).delaytime(0.375).room(0.5).gain(0.4).orbit(2)

// 5. Clicking Pop-Up Cursor Hats
$: s("[hh hh rim hh]*4").hpf(4400).crush(5).gain(0.24)
