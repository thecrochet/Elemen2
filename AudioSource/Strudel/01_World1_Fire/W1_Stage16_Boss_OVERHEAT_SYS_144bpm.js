setcps(144/60/4)
const flow = slider(2400, 400, 6500)

// 1. Evolving 16-Bar Stress Bass (Alert -> Chase -> Meltdown -> Overdrive)
$: note(`<
  [a1 ~ a1 a1 ~ a1 bb1 ~] [a1 ~ a1 a1 ~ bb1 a1 g1] [a1 ~ a1 a1 ~ a1 eb2 ~] [e1 ~ e1 f1 ~ g1 bb1 e1]
  [a1 a1 a2 a1]*4 [bb1 bb1 bb2 bb1]*4 [g1 g1 g2 g1]*4 [f1 f1 f2 f1 e1 e1 e2 e1]*2
  [a1*8] [bb1*8] [b1*8] [c2*4 db2*4]
  [a1 a2 bb1 a2]*4 [bb1 bb2 c2 bb2]*4 [eb2 eb1 d2 d1]*4 [e1 e2 f1 f2 g1 g2 bb1 e2]*2
>`).s("supersaw").lpf(flow).lpq(6).distort(0.72)
  .decay(0.11).sustain(0.25).gain(0.7).orbit(2)

// 2. Shifting Kick Pattern (Irregular -> Slam -> Panic Stomps -> Double-Kick)
$: s(`<
  [bd ~ ~ bd ~ ~ bd ~] [bd ~ ~ bd ~ ~ bd ~] [bd ~ ~ bd ~ ~ bd ~] [bd ~ bd ~ bd bd ~ bd]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd ~ ~ ~ bd ~ bd ~] [bd ~ ~ bd ~ ~ ~ bd] [bd ~ bd ~ bd ~ bd ~] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.35).gain(1.12).duck("2").duckdepth(0.82).duckattack(0.09)

// 3. Shifting Snare / Clap (Rim Ticks -> Full Slam -> Breakdown Roll -> Overdrive)
$: s(`<
  [~ ~ ~ rim] [~ ~ ~ rim] [~ ~ ~ rim] [~ rim ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]
  [~ ~ [sd,cp] ~] [~ ~ [sd,cp] ~] [~ [sd,cp] ~ [sd,cp]] [sd*8]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).distort(0.25).room(0.35).gain(0.82)

// 4. The "Kettle" Hum: Chromatic drone rising nonstop across all 16 bars
$: note("<a2 a2 bb2 bb2 b2 b2 c3 db3 d3 eb3 e3 f3 gb3 g3 ab3 a3>")
  .s("sawtooth").lpf(saw.range(350, 5200).slow(16)).lpq(11)
  .attack(0.05).sustain(0.9).distort(0.45).gain(0.3).orbit(2)

// 5. Crackling Static / Melting Plastic Hats
$: s(`<
  [hh*8] [hh*8] [hh*8] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
  [hh ~ hh*3 ~ hh*2 ~ hh*4] [hh*2 ~ hh*4 hh ~ hh*3] [hh*16] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
>`).hpf(4800).crush(4).gain(0.24)

// 6. Panicked Siren Lead
$: note(`<
  [~] [~] [~] [~ ~ a5 bb5]
  [a4 bb4 e5 a5]*2 [bb4 d5 f5 bb5]*2 [g4 bb4 d5 g5]*2 [e5 f5 g5 e5 bb4 e5 g4 e5]
  [a5 ~ ~ ~ bb5 ~ ~ ~] [~ ~ eb5 ~ e5 ~ ~ ~] [a5 ~ bb5 ~ b5 ~ c6 ~] [db6 d6 eb6 e6 f6 gb6 g6 ab6]
  [a5 bb5 a5 e5]*4 [bb5 c6 bb5 f5]*4 [eb6 d6 c6 bb5]*4 [a5 bb5 a5 g5 f5 e5 eb5 e5]*2
>`).s("sawtooth").lpf(flow).lpq(8).distort(0.35)
  .decay(0.1).sustain(0).delay(0.3).delaytime(0.1875).gain(0.28).orbit(2)
