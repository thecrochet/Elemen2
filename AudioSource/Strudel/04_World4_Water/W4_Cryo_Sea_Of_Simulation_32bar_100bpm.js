setcps(100/60/4)
const flow = slider(1050, 180, 3800)

// 1. Deep Sea-of-Simulation Sub & Rolling Coolant Bass (32-bar)
$: arrange(
  [8, note("<e1 e1 c1 c1 a0 a0 b0 b0>").s("sine").attack(0.55).sustain(0.88).release(1.4).gain(0.54)],
  [8, note("<e1*8 e1*8 c1*8 c1*8 a0*8 a0*8 b0*8 b0*4 d1*4>").s("supersaw").lpf(flow).lpq(2.4).decay(0.24).sustain(0.38).room(0.55).gain(0.62)],
  [8, note("<c1 c1 d1 d1 e1 e1 b0 b0*8>").s("supersaw").lpf(saw.range(240, 1800).slow(8)).attack(0.4).sustain(0.86).room(0.72).gain(0.58)],
  [8, note("<[e1 e2]*8 [c1 c2]*8 [a0 a1]*8 [b0 b1 d1 b1]*4>").s("supersaw").lpf(flow).lpq(3.2).distort(0.2).decay(0.2).sustain(0.34).room(0.52).gain(0.66)]
).orbit(2)

// 2. Frozen Cathedral Chords (Lush slow-breathing ocean swells)
$: arrange(
  [8, note("<[e2,b2,g3,d4] [e2,b2,g3,f#4] [c2,g2,e3,b3] [c2,g2,e3,d4] [a1,e2,c3,g3] [a1,e2,c3,b3] [b1,f#2,d3,a3] [b1,f#2,d#3,b3]>")
        .s("supersaw").lpf(560).lpq(1.5).attack(0.85).sustain(0.88).release(1.8).room(0.94).gain(0.32)],
  [8, note("<[e3,g3,b3,d4] [e3,g3,b3,f#4] [c3,e3,g3,b3] [c3,e3,g3,d4] [a2,c3,e3,g3] [a2,c3,e3,b3] [b2,d#3,f#3,b3] [b2,e3,f#3,a3]>")
        .s("supersaw").lpf(flow).lpq(1.8).attack(0.45).sustain(0.84).release(1.4).room(0.9).gain(0.34)],
  [8, note("<[c3,e3,g3,b3,d4] [c3,e3,g3,b3,e4] [d3,f#3,a3,c4,e4] [d3,f#3,a3,d4] [e3,g3,b3,f#4] [e3,g3,b3,d4] [b2,d#3,f#3,b3] [b2,f#3,a3,d#4]>")
        .s("supersaw").lpf(saw.range(420, 2600).slow(8)).attack(0.6).sustain(0.9).release(1.6).room(0.95).gain(0.38)],
  [8, note("<[e3,g3,b3,e4] [c3,e3,g3,e4] [a2,c3,e3,c4] [b2,d#3,f#3,b3]>")
        .s("supersaw").lpf(flow).lpq(2.2).attack(0.25).sustain(0.86).release(1.2).room(0.9).gain(0.38)]
).orbit(2)

// 3. Crystalline Sonar Bells & Inverted Ripples
$: arrange(
  [8, note("<[b4 ~ ~ g4 ~ ~ ~ ~] [f#4 ~ ~ ~ ~ ~ ~ ~] [g4 ~ ~ e4 ~ ~ ~ ~] [d4 ~ ~ ~ ~ ~ ~ ~] [e4 ~ ~ c4 ~ ~ ~ ~] [b4 ~ ~ a4 ~ g4 ~ ~] [f#4 ~ ~ ~ ~ ~ ~ ~] [b4 ~ ~ ~ ~ ~ ~ ~]>")
        .s("sine").attack(0.012).decay(0.42).sustain(0).release(1.0).delay(0.74).delaytime(0.5).delayfeedback(0.64).room(0.95).pan(sine.slow(6)).gain(0.4)],
  [8, note("<[e5 b4 g4 e4]*2 [d5 b4 g4 d4]*2 [e5 c5 g4 e4]*2 [b4 g4 e4 c4]*2 [c5 a4 e4 c4]*2 [g4 e4 c4 a3]*2 [d5 b4 f#4 d4]*2 [b4 f#4 d#4 b3]*2>")
        .s("triangle").lpf(flow).decay(0.22).sustain(0).delay(0.62).delaytime(0.375).delayfeedback(0.55).room(0.88).pan(sine.slow(4)).gain(0.38)],
  [8, note("<[~ ~ g5 ~ ~ ~ e5 ~] [~ ~ b5 ~ ~ ~ g5 ~] [~ ~ a5 ~ ~ ~ f#5 ~] [~ ~ d5 ~ ~ ~ ~ ~] [~ ~ b5 ~ ~ ~ g5 ~] [~ ~ f#5 ~ ~ ~ d5 ~] [~ ~ d#5 ~ ~ ~ b4 ~] [~ ~ f#5 ~ b5 ~ ~ ~]>")
        .s("sine").attack(0.01).decay(0.38).sustain(0).release(1.0).delay(0.75).delaytime(0.5).delayfeedback(0.64).room(0.96).pan(sine.slow(5)).gain(0.42)],
  [8, note("<[b4 ~ e5 ~ g5 ~ f#5 ~] [e5 ~ ~ ~ ~ ~ ~ ~] [g4 ~ c5 ~ e5 ~ d5 ~] [c5 ~ ~ ~ ~ ~ ~ ~] [e4 ~ a4 ~ c5 ~ b4 ~] [a4 ~ ~ g4 ~ e4 ~ ~] [f#4 ~ b4 ~ d#5 ~ f#5 ~] [e5 ~ ~ ~ ~ ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(2.2).attack(0.04).decay(0.5).sustain(0.32).release(0.85).delay(0.6).delaytime(0.375).room(0.9).gain(0.4)]
).orbit(2)

// 4. Submerged Heartbeat & Washed Cathedral Snare
$: arrange(
  [8, s("bd ~ ~ ~ ~ ~ ~ ~").lpf(210).gain(0.8)],
  [8, s("bd*4").lpf(280).gain(1.0)],
  [6, s("bd ~ ~ ~ ~ ~ bd ~").lpf(220).gain(0.86)],
  [2, s("<[bd*4] [bd bd bd*2 bd*2]>").lpf(320).gain(1.04)],
  [8, s("bd*4").lpf(340).gain(1.06)]
).duck("2").duckdepth(0.7).duckattack(0.18)

$: arrange(
  [8, s("~ ~ ~ rim ~ ~ ~ ~").lpf(1600).delay(0.45).delaytime(0.375).room(0.92).gain(0.28)],
  [8, s("~ [sd,rim] ~ sd").lpf(2000).room(0.88).gain(0.62)],
  [6, s("~ ~ ~ rim").lpf(1700).room(0.92).gain(0.3)],
  [2, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]>").lpf(2400).room(0.86).gain(0.72)],
  [8, s("~ [sd,cp] ~ [sd,cp]").lpf(2500).room(0.88).gain(0.72)]
)
$: arrange(
  [8, silence],
  [8, s("[~ hh hh oh]*4").bpf(sine.range(2400, 5600).slow(6)).room(0.75).gain(0.18)],
  [8, silence],
  [8, s("[hh hh oh hh]*4").hpf(3200).room(0.7).gain(0.22)]
)
