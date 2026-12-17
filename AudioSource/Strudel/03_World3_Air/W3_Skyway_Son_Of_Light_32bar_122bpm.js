setcps(122/60/4)
const flow = slider(2200, 380, 7200)

// 1. Sparkling Modular Light-Jet Arp (Continuous 32-bar shimmering evolution)
$: arrange(
  [8, note("<[a3 e4 c5 e4 a4 e4 c5 e4] [f3 c4 a4 c4 f4 c4 a4 c4] [c4 g4 e5 g4 c5 g4 e5 g4] [g3 d4 b4 d4 g4 d4 b4 d4]>")
        .s("triangle").lpf(flow).attack(0.008).decay(0.24).sustain(0).delay(0.55).delaytime(0.375).delayfeedback(0.48).room(0.84).pan(sine.slow(4)).gain(0.5)],
  [8, note("<[a3 c4 e4 g4 b4 g4 e4 c4]*2 [f3 a3 c4 e4 g4 e4 c4 a3]*2 [c4 e4 g4 b4 d5 b4 g4 e4]*2 [g3 b3 d4 f4 a4 f4 d4 b3]*2>")
        .s("triangle").lpf(flow).lpq(2.8).attack(0.006).decay(0.18).sustain(0).delay(0.48).delaytime(0.375).room(0.76).pan(sine.slow(3)).gain(0.52)],
  [8, note("<[f4 a4 c5 e5] [g4 b4 d5 g5] [a4 c5 e5 b5] [e4 g4 b4 e5]>")
        .s("sine").attack(0.015).decay(0.45).sustain(0).delay(0.68).delaytime(0.5).delayfeedback(0.58).room(0.92).pan(sine.slow(5)).gain(0.42)],
  [8, note("<[a3 c4 e4 a4 c5 e5 c5 a4]*2 [f3 a3 c4 f4 a4 c5 a4 f4]*2 [c4 e4 g4 c5 e5 g5 e5 c5]*2 [g3 b3 d4 g4 b4 d5 b4 g4]*2>")
        .s("triangle").lpf(flow).lpq(3.5).attack(0.006).decay(0.16).sustain(0).delay(0.48).delaytime(0.25).room(0.76).pan(sine.slow(2)).gain(0.54)]
).orbit(2)

// 2. Buoyant Pumping Sky Bass (32-bar)
$: arrange(
  [8, note("<a1 f1 c2 g1 a1 f1 d1 e1>").s("sine").attack(0.35).sustain(0.85).release(1.1).gain(0.48)],
  [8, note("<[a1 a2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2]*8>").s("sawtooth").lpf(1150).lpq(2.5).decay(0.18).sustain(0.28).gain(0.58)],
  [8, note("<f1 g1 a1 e1 f1 g1 c2 g1*8>").s("supersaw").lpf(saw.range(360, 2200).slow(8)).attack(0.25).sustain(0.82).room(0.7).gain(0.5)],
  [8, note("<[a1 a2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2 b1 g2]*4>").s("supersaw").lpf(flow).lpq(3).distort(0.22).decay(0.15).sustain(0.26).gain(0.64)]
).orbit(2)

// 3. Horizon Orchestral-Synth Chords
$: arrange(
  [8, note("<[a2,e3,b3,c4] [f2,c3,e3,a3] [c3,g3,b3,e4] [g2,d3,a3,b3]>").s("supersaw").lpf(950).attack(0.7).sustain(0.85).release(1.5).room(0.9).gain(0.28)],
  [8, note("<[a2,c3,e3,g3] [f2,a2,c3,e3] [c3,e3,g3,b3] [g2,b2,d3,g3]>").s("supersaw").lpf(flow).attack(0.2).sustain(0.82).release(0.9).room(0.82).gain(0.3)],
  [8, note("<[f2,c3,e3,a3] [g2,d3,f#3,b3] [a2,e3,g3,c4] [e2,b2,d3,g3]>").s("supersaw").lpf(saw.range(520, 3200).slow(8)).attack(0.5).sustain(0.88).release(1.4).room(0.92).gain(0.34)],
  [8, note("<[a2,e3,c4,e4] [f2,c3,a3,e4] [c3,g3,e4,b4] [g2,d3,b3,g4]>").s("supersaw").lpf(flow).attack(0.16).sustain(0.86).release(1.0).room(0.84).gain(0.34)]
).orbit(2)

// 4. Soaring Skyway Melody
$: arrange(
  [8, silence],
  [8, note("<[e5 ~ ~ g5 ~ e5 ~ c5] [a4 ~ ~ c5 ~ a4 ~ ~] [g4 ~ c5 ~ e5 ~ d5 ~] [b4 ~ ~ ~ ~ ~ ~ ~] [e5 ~ ~ a5 ~ g5 ~ e5] [f5 ~ ~ e5 ~ c5 ~ a4] [g5 ~ ~ e5 ~ d5 ~ c5] [d5 ~ ~ ~ ~ ~ ~ ~]>")
        .s("sine").attack(0.03).decay(0.45).sustain(0.35).release(0.7).delay(0.55).delaytime(0.375).room(0.86).gain(0.38)],
  [8, silence],
  [8, note("<[a5 ~ ~ g5 ~ e5 ~ c5] [f5 ~ ~ e5 ~ c5 ~ a4] [g5 ~ ~ e5 ~ g5 ~ c6] [b5 ~ ~ g5 ~ d5 ~ b4] [a5 ~ c6 ~ b5 ~ g5 ~] [f5 ~ a5 ~ g5 ~ e5 ~] [e5 ~ g5 ~ c6 ~ e6 ~] [d6 ~ ~ ~ b5 ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(2.2).attack(0.025).decay(0.45).sustain(0.32).release(0.7).delay(0.5).delaytime(0.375).room(0.84).gain(0.38)]
).orbit(2)

// 5. Crisp Air Drums & Panning Wind Hats
$: arrange(
  [8, silence],
  [8, s("bd*4").lpf(420).gain(0.94)],
  [6, silence],
  [2, s("<[bd ~ bd ~ bd ~ bd ~] [bd*4]>").lpf(460).gain(0.96)],
  [8, s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>").lpf(480).gain(1.02)]
).duck("2").duckdepth(0.7).duckattack(0.13)

$: arrange(
  [8, silence],
  [8, s("~ [rim,cp] ~ [rim,cp]").hpf(550).room(0.72).gain(0.62)],
  [6, silence],
  [2, s("<[~ rim ~ rim] [sd*2 cp*2 sd*2 [sd,cp]*2]>").hpf(500).room(0.7).gain(0.68)],
  [8, s("~ [sd,cp] ~ [sd,cp]").hpf(420).room(0.68).gain(0.72)]
)
$: arrange(
  [4, silence],
  [4, s("hh*8").hpf(6600).room(0.68).gain(0.16)],
  [8, s("hh*16").bpf(sine.range(2400, 7600).slow(4)).pan(sine.slow(2)).room(0.6).gain(0.22)],
  [8, s("hh*8").hpf(7000).room(0.75).gain(0.15)],
  [8, s("hh*16").bpf(sine.range(2000, 8200).slow(2)).pan(sine.slow(1.5)).room(0.55).gain(0.24)]
)
