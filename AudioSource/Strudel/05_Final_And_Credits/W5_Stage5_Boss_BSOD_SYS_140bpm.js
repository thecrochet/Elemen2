setcps(140/60/4)
const flow = slider(2400, 380, 6800)

// 1. Multi-Element Bass (Earth Stomp -> Fire Gallop -> Glitch Wipe -> Aether Surge)
$: note(`<
  [a1 ~ a1 a1 ~ a1 c2 b1] [f1 ~ f1 f1 ~ f1 a1 g1] [d1 ~ d1 d1 ~ d1 f1 e1] [e1 ~ e1 g1 ~ f1 e1 d1]
  [a1 a1 a1 a2]*4 [f1 f1 f1 f2]*4 [c2 c2 c2 c3]*4 [g1 g1 g1 g2]*4
  [a1*8] [bb1*8] [c2*8] [e1*4 g1*4]
  [d1*8] [e1*8] [f#1*8] [a1*8]
>`).s("supersaw").lpf(flow).lpq(5.5).distort(0.6)
  .decay(0.12).sustain(0.25).gain(0.7).orbit(2)

// 2. Hybrid Drums (Earth Stomp -> Fire 4-on-Floor -> BSOD Glitch -> Anthem Drive)
$: s(`<
  [bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ bd ~] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd ~ bd*2 ~ bd ~ bd ~] [bd ~ ~ bd*2 bd ~ bd ~] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
>`).distort(0.3).gain(1.12).duck("2").duckdepth(0.8).duckattack(0.1)

$: s(`<
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ rim*2 [sd,cp] ~] [~ [sd,cp] rim*2 ~] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
>`).distort(0.22).room(0.42).gain(0.82)

// 3. Water / Aether Chords (Submerged tension -> Blinding A-Major Anthem in bars 13-16)
$: note(`<
  [a2,c3,e3,g3] [f2,a2,c3,e3] [d2,f2,a2,c3] [e2,g2,b2,d3]
  [~] [~] [~] [~]
  [a2,e3,bb3] [bb2,f3,c4] [c3,g3,d4] [e3,g#3,b3]
  [d3,f#3,a3,c#4] [e3,g#3,b3,c#4] [f#3,a3,c#4,e4] [a2,c#3,e3,b3]
>`).s("supersaw").lpf(flow).attack(0.12).sustain(0.8).release(0.6).room(0.75).gain(0.32).orbit(2)

// 4. Fire Acid Arp + Air Harp Fusion
$: note(`<
  [~] [~] [~] [a3 c4 e4 a4]*2
  [a3 c4 e4 a4]*4 [f3 a3 c4 f4]*4 [c4 e4 g4 c5]*4 [g3 b3 d4 g4]*4
  [a4 bb4 e5 a5]*2 [bb4 d5 f5 bb5]*2 [c5 e5 g5 c6]*2 [e5 g#5 b5 e6]*2
  [d4 f#4 a4 c#5 e5 c#5 a4 f#4] [e4 g#4 b4 c#5 e5 c#5 b4 g#4] [f#4 a4 c#5 e5 f#5 e5 c#5 a4] [a4 c#5 e5 a5 e5 c#5 b4 a4]
>`).s("triangle").lpf(flow).lpq(6).decay(0.14).sustain(0)
  .delay(0.38).delaytime(0.25).room(0.65).pan(sine.slow(3)).gain(0.36).orbit(2)

// 5. Soaring Final Lead
$: note(`<
  [a4 ~ ~ g4 ~ e4 ~ ~] [f4 ~ ~ e4 ~ c4 ~ ~] [d4 ~ ~ c4 ~ a3 ~ ~] [e4 ~ ~ ~ ~ ~ ~ ~]
  [a4 ~ e4 a4 ~ c5 ~ a4] [f4 ~ c4 f4 ~ a4 ~ f4] [c5 ~ g4 c5 ~ e5 ~ c5] [b4 ~ g4 d5 ~ b4 ~ g4]
  [a5 ~ ~ bb5 ~ ~ e5 ~] [bb5 ~ ~ c6 ~ ~ f5 ~] [c6 ~ ~ d6 ~ ~ g5 ~] [e6 ~ ~ d6 b5 ~ g#5 ~]
  [f#5 ~ ~ e5 ~ c#5 ~ ~] [e5 ~ ~ c#5 ~ b4 ~ ~] [a4 ~ b4 c#5 ~ e5 ~ c#5] [e5 ~ ~ ~ ~ ~ ~ ~]
>`).s("sawtooth").lpf(flow).lpq(5).distort(0.28)
  .decay(0.25).sustain(0.2).delay(0.4).delaytime(0.375).room(0.6).gain(0.4).orbit(2)

// 6. Glitch & Overdrive Hats
$: s("hh*16").hpf(4800).crush(5).gain(0.24)
