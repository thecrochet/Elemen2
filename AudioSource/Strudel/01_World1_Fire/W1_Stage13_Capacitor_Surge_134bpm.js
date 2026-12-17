setcps(134/60/4)
const flow = slider(2200, 340, 6800)

// 1. Galloping Charge Bass (F# Minor 16-Bar — razor snappy)
$: note(`<
  [f#1 f#2 ~ f#1 ~ a1 g#1 f#1] [e1 e2 ~ e1 ~ g#1 f#1 e1] [d1 d2 ~ d1 ~ f#1 e1 d1] [c#1 c#2 ~ c#1 e1 f#1 g#1 c#2]
  [f#1 f#1 f#2 f#1]*4 [e1 e1 e2 e1]*4 [d1 d1 d2 d1]*4 [c#1 c#1 c#2 c#1 e1 e1 g#1 c#2]*2
  [a1 a2]*8 [e1 e2]*8 [b0 b1]*8 [f#1 f#2 e1 e2]*4
  [d1 d2 d1 d2]*4 [e1 e2 e1 e2]*4 [f#1 f#2 a1 f#2]*4 [c#1 c#2 d1 d2 e1 e2 g#1 c#2]*2
>`).s("sawtooth").lpf(flow).lpq(7.5).distort(0.62)
  .decay(0.1).sustain(0.16).gain(0.7).orbit(2)

// 2. Drive: Snappy Electro-Breakbeat Kick + Crushed Rim/Clap Sparks
$: s(`<
  [bd ~ ~ bd ~ ~ bd ~] [bd ~ bd*2 ~ bd ~ ~ bd] [bd ~ ~ bd bd ~ bd ~] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd ~ bd*2 bd ~ ~ bd ~] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.28).gain(1.14).duck("2").duckdepth(0.84).duckattack(0.09)

$: s(`<
  [~ [sd,cp] ~ rim*2] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).crush(6).room(0.38).gain(0.84)

// 3. Choppy Staccato Capacitor Chords (Gated rhythmic bursts)
$: note(`<
  [f#3,a3,c#4] [e3,g#3,b3] [d3,f#3,a3] [c#3,e#3,g#3]
  [f#3,a3,c#4] [e3,g#3,b3] [d3,f#3,a3] [c#3,e#3,g#3]
  [a3,c#4,e4] [e3,g#3,b3] [b3,d4,f#4] [f#3,a3,c#4]
  [d3,f#3,a3,c#4] [e3,g#3,b3,e4] [f#3,a3,c#4,f#4] [c#3,e#3,g#3,c#4]
>`).struct("x ~ x ~ ~ x ~ x")
  .s("supersaw").lpf(flow).lpq(4.5).distort(0.32).crush(7)
  .decay(0.14).sustain(0.04).room(0.45).gain(0.38).orbit(2)

// 4. Rising Voltage-Arc Arp & Cutting Synth Riff
$: note(`<
  [f#4 c#5 a4 f#4]*2 [e4 b4 g#4 e4]*2 [d4 a4 f#4 d4]*2 [c#4 g#4 e#4 c#4]*2
  [f#4 ~ a4 c#5 ~ b4 a4 f#4] [e4 ~ g#4 b4 ~ a4 g#4 e4] [d4 ~ f#4 a4 ~ g#4 f#4 d4] [c#4 ~ e#4 g#4 ~ b4 g#4 e#4]
  [c#5 ~ ~ e5 ~ c#5 ~ a4] [b4 ~ ~ e5 ~ b4 ~ g#4] [d5 ~ ~ f#5 ~ e5 ~ d5] [c#5 ~ ~ ~ b4 ~ ~ ~]
  [f#5 ~ a5 ~ f#5 ~ d5 ~] [g#5 ~ b5 ~ g#5 ~ e5 ~] [a5 ~ c#6 ~ a5 ~ f#5 ~] [g#5 ~ ~ e#5 c#5 ~ g#4 ~]
>`).s("sawtooth").lpf(flow).lpq(6.5).distort(0.3).crush(7)
  .decay(0.16).sustain(0.08).delay(0.34).delaytime(0.1875).pan(sine.slow(3)).gain(0.4).orbit(2)

// 5. Electric Static Hats
$: s("hh*16").hpf(5200).crush(5).gain(0.25)
