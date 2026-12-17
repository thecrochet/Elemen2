setcps(124/60/4)
const flow = slider(1850, 280, 6200)

// 1. Modular Ostinato Arp (32-bar evolving Tron-style pulse)
$: arrange(
  [8, note("<[a2 e3 a3 c4 e4 c4 a3 e3] [a2 e3 a3 b3 e4 b3 a3 e3] [f2 c3 f3 a3 c4 a3 f3 c3] [g2 d3 g3 b3 d4 b3 g3 d3]>")
        .s("triangle").lpf(flow).lpq(3.2).attack(0.008).decay(0.22).sustain(0).delay(0.48).delaytime(0.375).room(0.72).gain(0.46)],
  [8, note("<[a3 c4 e4 a4]*4 [g3 b3 d4 g4]*4 [f3 a3 c4 f4]*4 [e3 g#3 b3 e4]*4>")
        .s("sawtooth").lpf(flow).lpq(5.5).distort(0.28).decay(0.14).sustain(0).delay(0.38).delaytime(0.25).room(0.55).gain(0.42)],
  [8, note("<[f3 c4 a4 c4] [g3 d4 b4 d4] [a3 e4 c5 e4] [e3 b3 g#4 b3]>")
        .s("triangle").lpf(sine.range(420, 2600).slow(8)).lpq(4).decay(0.3).sustain(0).delay(0.58).delaytime(0.375).room(0.86).pan(sine.slow(4)).gain(0.44)],
  [8, note("<[a3 e4 a4 c5 e5 c5 a4 e4]*2 [f3 c4 f4 a4 c5 a4 f4 c4]*2 [c4 g4 c5 e5 g5 e5 c5 g4]*2 [e3 b3 e4 g#4 b4 e5 b4 g#4]*2>")
        .s("sawtooth").lpf(flow).lpq(6).distort(0.34).decay(0.12).sustain(0).delay(0.4).delaytime(0.25).room(0.6).pan(sine.slow(2)).gain(0.46)]
).orbit(2)

// 2. Deep Cathedral Sub & Driving Grid Bass (32-bar)
$: arrange(
  [8, note("<a1 a1 f1 g1 a1 a1 d1 e1>").s("supersaw").lpf(420).attack(0.35).sustain(0.85).release(0.9).room(0.65).gain(0.56)],
  [8, note("<[a1 a2]*8 [g1 g2]*8 [f1 f2]*8 [e1 e2 g1 e2]*4>").s("supersaw").lpf(flow).lpq(4.5).distort(0.5).decay(0.14).sustain(0.24).gain(0.68)],
  [8, note("<f1 g1 a1 e1 f1 g1 d1 e1*8>").s("supersaw").lpf(saw.range(280, 2400).slow(8)).lpq(3.5).distort(0.3).attack(0.12).sustain(0.8).gain(0.62)],
  [8, note("<[a1 a1 a2 a1]*4 [f1 f1 f2 f1]*4 [c2 c2 c3 c2]*4 [e1 e2 g1 e2 b1 e2 g#1 e2]*2>").s("supersaw").lpf(flow).lpq(5.5).distort(0.62).decay(0.12).sustain(0.26).gain(0.72)]
).orbit(2)

// 3. Monumental Orchestral-Synth Brass Swells (Signature Wide Chords)
$: arrange(
  [8, note("<[a2,e3,c4] [a2,e3,b3] [f2,c3,a3] [g2,d3,b3]>").s("supersaw").lpf(680).lpq(1.6).attack(0.6).sustain(0.88).release(1.4).room(0.88).gain(0.34)],
  [8, note("<[a2,e3,c4] [g2,d3,b3] [f2,c3,a3] [e2,b2,g#3]>").s("supersaw").lpf(flow).lpq(2).attack(0.22).sustain(0.82).release(0.9).room(0.76).gain(0.32)],
  [8, note("<[f2,c3,a3,e4] [g2,d3,b3,d4] [a2,e3,c4,e4] [e2,b2,g#3,e4]>").s("supersaw").lpf(saw.range(500, 3400).slow(8)).lpq(2.2).attack(0.45).sustain(0.9).release(1.3).room(0.9).gain(0.4)],
  [8, note("<[a2,e3,c4,a4] [f2,c3,a3,f4] [c3,g3,e4,c5] [e2,b2,g#3,e4]>").s("supersaw").lpf(flow).lpq(2.5).distort(0.2).attack(0.15).sustain(0.88).release(1.0).room(0.82).gain(0.38)]
).orbit(2)

// 4. Heroic Lead Theme (Enters Act 2 -> Soars in Act 4)
$: arrange(
  [8, silence],
  [8, note("<[e5 ~ ~ c5 ~ a4 ~ ~] [d5 ~ ~ b4 ~ g4 ~ ~] [c5 ~ ~ a4 ~ f4 ~ ~] [b4 ~ ~ g#4 ~ e4 ~ ~] [e5 ~ ~ a5 ~ g5 ~ e5] [d5 ~ ~ g5 ~ d5 ~ b4] [c5 ~ ~ f5 ~ c5 ~ a4] [b4 ~ ~ ~ ~ ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(3).attack(0.03).decay(0.42).sustain(0.28).release(0.6).delay(0.45).delaytime(0.375).room(0.72).gain(0.38)],
  [8, note("<[a4 ~ ~ ~ ~ ~ ~ ~] [b4 ~ ~ ~ ~ ~ ~ ~] [c5 ~ ~ ~ e5 ~ ~ ~] [b4 ~ ~ ~ ~ ~ ~ ~] [a4 ~ c5 ~ e5 ~ ~ ~] [d5 ~ ~ ~ b4 ~ ~ ~] [f5 ~ ~ ~ d5 ~ ~ ~] [e5 ~ ~ ~ g#5 ~ b5 ~]>")
        .s("triangle").lpf(2800).attack(0.08).decay(0.55).sustain(0.4).release(0.9).delay(0.55).delaytime(0.5).room(0.88).gain(0.38)],
  [8, note("<[a5 ~ ~ e5 ~ c5 ~ a4] [f5 ~ ~ c5 ~ a4 ~ ~] [g5 ~ ~ e5 ~ c5 ~ g4] [b5 ~ ~ g#5 ~ e5 ~ ~] [a5 ~ c6 ~ b5 ~ a5 ~] [f5 ~ a5 ~ g5 ~ f5 ~] [e5 ~ g5 ~ c6 ~ g5 ~] [b5 ~ ~ ~ e6 ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(4).distort(0.24).attack(0.02).decay(0.4).sustain(0.3).release(0.6).delay(0.42).delaytime(0.375).room(0.75).gain(0.42)]
).orbit(2)

// 5. Kick Drum (Silence -> Heartbeat -> 4-on-floor -> Breakdown Build -> Slam Climax)
$: arrange(
  [4, silence],
  [4, s("bd ~ ~ ~ bd ~ ~ ~").lpf(320).gain(0.9)],
  [8, s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*2]>").distort(0.22).gain(1.1)],
  [6, s("bd ~ ~ ~ ~ ~ bd ~").lpf(280).gain(0.88)],
  [2, s("<[bd*4] [bd bd bd*2 bd*4]>").distort(0.28).gain(1.12)],
  [8, s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]>").distort(0.28).gain(1.16)]
).duck("2").duckdepth(0.8).duckattack(0.12)

// 6. Snares, Rims & Hats
$: arrange(
  [4, silence],
  [4, s("~ ~ rim ~").lpf(2200).room(0.8).gain(0.35)],
  [8, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]>").room(0.55).gain(0.8)],
  [6, s("~ ~ rim ~ ~ ~ rim*2 ~").lpf(2000).room(0.85).gain(0.32)],
  [2, s("<[~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]>").room(0.55).gain(0.84)],
  [8, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]>").distort(0.16).room(0.5).gain(0.86)]
)
$: arrange(
  [8, silence],
  [8, s("[hh hh oh hh]*4").hpf(4400).gain(0.24)],
  [8, s("hh*8").bpf(sine.range(1800, 5600).slow(4)).room(0.6).gain(0.18)],
  [8, s("hh*16").hpf(4600).distort(0.14).gain(0.26)]
)
