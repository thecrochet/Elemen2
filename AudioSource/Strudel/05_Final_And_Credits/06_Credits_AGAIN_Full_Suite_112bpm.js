setcps(112/60/4)

// =========================================================================
// "AGAIN?" — THE ELEMENTO CREDITS SUITE (104 Bars · ~3:43 · 112 BPM)
// =========================================================================

// 1. CRT HUM & WARM SUB FLOOR (Void -> Hub -> Air -> Aether -> Nature -> Fade)
$: arrange(
  [8,  note("[a1,e2]").s("sawtooth").lpf(sine.range(75, 145).slow(8)).lpq(3).gain(0.22).room(0.7)],
  [12, note("<a1 g1 f1 e1>").s("sine").attack(0.3).release(0.8).gain(0.38)],
  [28, silence],
  [12, note("<a1 f1 d1 e1>").s("triangle").lpf(380).attack(0.2).release(0.8).gain(0.55)],
  [20, silence],
  [8,  note("<d1 e1 f#1 a1>").s("sine").attack(0.05).release(0.4).gain(0.45)],
  [8,  note("<d1 e1 f#1 a1>").s("sine").attack(0.35).release(1.1).gain(0.36)],
  [8,  note("<[a1,e2] [a1,e2] [a1,e2] [a1,e2] a1 ~ ~ ~>").s("sine").attack(0.4).release(1.8).gain(0.22)]
).orbit(2)

// 2. DRIVING SYNTH BASS (Fire -> Earth -> Water -> BSOD -> Aether)
$: arrange(
  [20, silence],
  [8,  note("<[a1 ~ a1 a2 ~ a1 g1 a1] [f1 ~ f1 f2 ~ f1 e1 f1] [c2 ~ c2 c3 ~ c2 b1 c2] [g1 ~ g1 g2 ~ e1 g1 ~]>")
         .s("sawtooth").lpf(1250).lpq(5).distort(0.38).decay(0.18).sustain(0.25).gain(0.65)],
  [8,  note("<[a1 a2]*8 [f1 f2]*8 [c2 c3]*8 [g1 g2]*8>")
         .s("supersaw").lpf(1900).lpq(4).distort(0.42).decay(0.14).sustain(0.2).gain(0.66)],
  [12, note("<[d1 ~ d1 d1 ~ d1 f1 e1] [d1 ~ d1 d1 ~ d1 g1 f1] [c1 ~ c1 c1 ~ c1 e1 d1] [a1 ~ a1 g1 ~ f1 e1 c1]>")
         .s("sawtooth").lpf(1050).lpq(5).distort(0.5).decay(0.22).sustain(0.35).gain(0.7)],
  [12, silence],
  [12, note("<a1*8 f1*8 e1*8 d1*8>")
         .s("supersaw").lpf(540).lpq(2).decay(0.24).sustain(0.38).room(0.55).gain(0.58)],
  [8,  note("<[a1 a1 a1 a2]*4 [f1 f1 f1 f2]*4 [c2 c2 c2 c3]*4 [g1 g1 g1 g2]*4 [a1 a1 a1 a2]*4 [f1 f1 f1 f2]*4 [d2 d2 d2 d3]*4 [e1 e1 e1 e2 e1 e1 e2 g1 e1 e1 e1 e2 g1 e2 f1 e2]>")
         .s("supersaw").lpf(2500).lpq(5).distort(0.6).decay(0.11).sustain(0.22).gain(0.68)],
  [8,  note("<d1*8 e1*8 f#1*8 a1*8>")
         .s("supersaw").lpf(2200).lpq(3).distort(0.22).decay(0.16).sustain(0.3).gain(0.64)],
  [16, silence]
).orbit(2)

// 3. CHORDS & PADS (Hub -> Earth Stabs -> Water -> Aether Anthem -> Nature -> "AGAIN?")
$: arrange(
  [8,  silence],
  [12, note("<[a2,e3,b3,c4] [g2,d3,e3,b3] [f2,c3,e3,a3] [e2,b2,d3,g3]>")
         .s("supersaw").lpf(620).lpq(1.5).attack(0.7).sustain(0.8).release(1.4).room(0.85).gain(0.28)],
  [16, silence],
  [12, note("<[d2,a2] [f2,c3] [c2,g2] [a2,e3]>").struct("x ~ ~ ~ ~ ~ x ~")
         .s("supersaw").lpf(1300).lpq(3).distort(0.32).decay(0.38).sustain(0.1).room(0.5).gain(0.44)],
  [12, silence],
  [12, note("<[a2,c3,e3,g3] [f2,a2,c3,e3] [e2,g2,b2,d3] [d2,f2,a2,c3]>")
         .s("supersaw").lpf(680).attack(0.45).release(1.2).room(0.88).gain(0.3)],
  [8,  silence],
  [8,  note("<[d3,f#3,a3,c#4] [e3,g#3,b3,c#4] [f#3,a3,c#4,e4] [a2,c#3,e3,b3]>")
         .s("supersaw").lpf(2800).lpq(1.5).attack(0.18).sustain(0.85).release(0.9).room(0.75).gain(0.38)],
  [8,  note("<[d3,f#3,a3,c#4] [e3,g#3,b3,c#4] [f#3,a3,c#4,e4] [a2,c#3,e3,b3]>")
         .s("triangle").lpf(1100).attack(0.6).sustain(0.75).release(1.6).room(0.9).gain(0.36)],
  [8,  note("<[a2,e3,b3,c#4] [a2,e3,b3,c#4] [a2,e3,b3,c#4] ~ ~ ~ ~ ~>")
         .s("triangle").lpf(720).attack(0.8).sustain(0.6).release(2.4).room(0.95).gain(0.3)]
).orbit(2)

// 4. MAIN MELODIC VOICE (Void -> Hub -> Fire Arp -> Air Harp -> Water Drops -> BSOD -> Aether -> Squirrel)
$: arrange(
  [8,  note("<[~] [e3 ~ ~ ~] [~] [f3 ~ ~ ~] [~] [~] [b3 ~ ~ a3] [~]>")
         .s("triangle").lpf(380).attack(0.22).decay(1.1).sustain(0.1).release(2.0).delay(0.55).delaytime(0.5).room(0.9).gain(0.36)],
  [12, note("<[~ ~ e4 ~ ~ ~ ~ ~] [~ ~ ~ ~ d4 ~ b3 ~] [~ ~ c4 ~ ~ ~ ~ ~] [~ ~ ~ ~ b3 ~ g3 ~]>")
         .s("triangle").lpf(1200).decay(0.3).sustain(0).delay(0.5).delaytime(0.375).room(0.75).gain(0.34)],
  [8,  silence],
  [8,  note("<[a3 c4 e4 a4]*4 [f3 a3 c4 f4]*4 [c4 e4 g4 c5]*4 [g3 b3 d4 g4]*4>")
         .s("sawtooth").lpf(2200).lpq(6).decay(0.12).sustain(0).delay(0.35).delaytime(0.375).gain(0.4)],
  [12, silence],
  [12, note("<[a3 c4 e4 g4 b4 g4 e4 c4] [f3 a3 c4 e4 g4 e4 c4 a3] [d3 f3 a3 c4 e4 c4 a3 f3] [e3 g3 b3 d4 g4 d4 b3 g3]>")
         .s("triangle").lpf(2400).attack(0.01).decay(0.28).sustain(0).release(0.35).delay(0.55).delaytime(0.375).delayfeedback(0.5).room(0.78).gain(0.56)],
  [12, note("<[e5 ~ a5 ~ ~ g5 ~ e5] [c5 ~ f5 ~ ~ e5 ~ c5] [b4 ~ e5 ~ ~ d5 ~ b4] [a4 ~ d5 ~ ~ c5 ~ a4]>")
         .s("sine").attack(0.01).decay(0.28).sustain(0).delay(0.68).delaytime(0.45).delayfeedback(0.58).room(0.9).pan(sine.slow(5)).gain(0.4)],
  [8,  note("<[a4 ~ e4 a4 ~ g4 ~ e4] [f4 ~ c4 f4 ~ e4 ~ c4] [c5 ~ g4 c5 ~ b4 ~ g4] [g4 ~ d4 g4 ~ f4 ~ d4] [a4 ~ e4 a4 ~ c5 ~ a4] [f4 ~ c4 f4 ~ a4 ~ f4] [d5 ~ a4 d5 ~ c5 ~ a4] [e5 ~ ~ d5 b4 ~ ~ ~]>")
         .s("sawtooth").lpf(2800).lpq(5).distort(0.28).decay(0.2).sustain(0.15).delay(0.35).delaytime(0.375).room(0.5).gain(0.44)],
  [8,  note("<[f#5 ~ ~ e5 ~ c#5 ~ ~] [e5 ~ ~ c#5 ~ b4 ~ ~] [a4 ~ b4 c#5 ~ e5 ~ c#5] [e5 ~ ~ ~ ~ ~ ~ ~]>")
         .s("supersaw").lpf(3200).attack(0.03).decay(0.45).sustain(0.35).release(0.6).delay(0.45).delaytime(0.375).room(0.7).gain(0.42)],
  [8,  note("<[d4 f#4 a4 c#5 ~ a4 f#4 ~] [e4 g#4 b4 e5 ~ b4 g#4 ~] [f#4 a4 c#5 f#5 ~ c#5 a4 ~] [a4 ~ e5 ~ c#5 ~ a4 ~]>")
         .s("triangle").lpf(2100).attack(0.02).decay(0.45).sustain(0).release(0.7).delay(0.58).delaytime(0.375).delayfeedback(0.5).room(0.88).gain(0.42)],
  [8,  note("<[~] [~] [~] [~] [c#5 ~ e5 ~] [~] [~] [~]>")
         .s("sine").attack(0.02).decay(0.6).sustain(0).release(1.6).delay(0.65).delaytime(0.5).delayfeedback(0.55).room(0.95).gain(0.34)]
).orbit(2)

// 5. COUNTER-LAYER (Air Sparkles + BSOD Returning Fire Arp + Aether Returning Air Harp)
$: arrange(
  [48, silence],
  [12, note("<[~ e5 ~ b4 ~ g5 ~ e5] [~ c5 ~ g4 ~ e5 ~ c5] [~ a4 ~ e5 ~ c5 ~ a4] [~ b4 ~ g5 ~ d5 ~ b4]>")
         .s("sine").decay(0.35).sustain(0).delay(0.6).delaytime(0.25).room(0.85).pan(sine.slow(3)).gain(0.34)],
  [12, silence],
  [8,  note("<[a3 c4 e4 a4]*4 [f3 a3 c4 f4]*4 [c4 e4 g4 c5]*4 [g3 b3 d4 g4]*4 [a3 c4 e4 a4]*4 [f3 a3 c4 f4]*4 [d3 f3 a3 d4]*4 [e3 g3 b3 e4]*4>")
         .s("sawtooth").lpf(2200).lpq(7).decay(0.1).sustain(0).delay(0.28).delaytime(0.25).gain(0.3)],
  [8,  note("<[d4 f#4 a4 c#5 e5 c#5 a4 f#4] [e4 g#4 b4 c#5 e5 c#5 b4 g#4] [f#4 a4 c#5 e5 f#5 e5 c#5 a4] [a4 c#5 e5 a5 e5 c#5 b4 a4]>")
         .s("triangle").lpf(3000).attack(0.01).decay(0.22).sustain(0).delay(0.45).delaytime(0.375).room(0.75).pan(sine.slow(4)).gain(0.38)],
  [16, silence]
).orbit(2)

// 6. KICK DRUM (Sidechains Orbit 2 whenever active)
$: arrange(
  [8,  silence],
  [12, s("bd ~ ~ ~").lpf(240).gain(0.78)],
  [16, s("bd*4").gain(1.0)],
  [12, s("bd ~ ~ bd bd ~ ~ ~").distort(0.25).gain(1.12)],
  [12, silence],
  [12, s("bd*4").lpf(250).gain(0.92)],
  [8,  s("<[bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd*4] [bd bd bd*2 bd*4]>").distort(0.25).gain(1.08)],
  [8,  s("bd*4").gain(1.02)],
  [16, silence]
).duck("2").duckdepth(0.72).duckattack(0.13)

// 7. SNARE, CLAP & HARDWARE TICKS
$: arrange(
  [8,  s("<[~] [~ ~ rim ~ ~ ~ ~ ~] [~] [~ ~ ~ ~ ~ rim*2 ~ ~] [~] [~] [~ rim ~ ~ ~ ~ ~ ~] [~]>")
         .bpf(1400).crush(5).delay(0.45).delaytime(0.375).room(0.85).gain(0.16)],
  [12, s("~ ~ rim ~").lpf(1800).room(0.8).gain(0.26)],
  [16, s("~ [sd,cp] ~ [sd,cp]").room(0.45).gain(0.74)],
  [12, s("~ [sd,cp] ~ [sd,cp]").lpf(2800).room(0.55).gain(0.84)],
  [12, silence],
  [12, s("~ sd ~ sd").lpf(1400).room(0.9).gain(0.4)],
  [8,  s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]>")
         .distort(0.18).room(0.4).gain(0.82)],
  [8,  s("~ [sd,cp] ~ [sd,cp]").room(0.6).gain(0.76)],
  [16, silence]
)

// 8. HI-HATS & AIR SHIMMER
$: arrange(
  [20, silence],
  [8,  s("[hh hh oh hh]*4").hpf(4200).decay(0.08).gain(0.24)],
  [8,  s("hh*16").hpf(4500).gain(0.25)],
  [12, s("[~ hh]*4").distort(0.2).gain(0.28)],
  [12, s("hh*8").hpf(6500).room(0.65).gain(0.16)],
  [12, silence],
  [8,  s("hh*16").hpf(5000).crush(5).gain(0.25)],
  [8,  s("hh*16").hpf(5200).room(0.4).gain(0.24)],
  [16, silence]
)
