setcps(132/60/4)
const flow = slider(2100, 300, 6800)

// 1. Jagged Derezzed Grid Ostinato (32-bar)
$: arrange(
  [8, note("<[c#3 ~ g#3 ~ e3 ~ ~ ~] [c#3 ~ g#3 ~ d#3 ~ ~ ~] [a2 ~ e3 ~ c#3 ~ ~ ~] [g#2 ~ d#3 ~ c3 ~ ~ ~]>")
        .s("sawtooth").lpf(1400).lpq(5).crush(7).decay(0.18).sustain(0).delay(0.45).delaytime(0.375).room(0.75).gain(0.4)],
  [8, note("<[c#4 e4 g#4 c#5 e4 g#4 c#5 g#4]*2 [b3 d#4 f#4 b4 d#4 f#4 b4 f#4]*2 [a3 c#4 e4 a4 c#4 e4 a4 e4]*2 [g#3 c4 d#4 g#4 c4 d#4 f#4 d#4]*2>")
        .s("sawtooth").lpf(flow).lpq(6.5).distort(0.46).crush(6).decay(0.11).sustain(0.05).delay(0.3).delaytime(0.25).gain(0.44)],
  [8, note("<[a4 ~ ~ ~ e4 ~ ~ ~] [b4 ~ ~ ~ f#4 ~ ~ ~] [c#5 ~ ~ ~ g#4 ~ ~ ~] [c5 ~ ~ ~ g#4 ~ ~ ~]>")
        .s("triangle").lpf(sine.range(450, 3200).slow(8)).crush(6).decay(0.35).sustain(0).delay(0.6).delaytime(0.375).room(0.88).pan(sine.slow(3)).gain(0.4)],
  [8, note("<[c#4 e4 g#4 c#5]*4 [a3 c#4 e4 a4]*4 [e4 g#4 b4 e5]*4 [g#3 c4 d#4 g#4 c4 d#4 g#4 c5]*2>")
        .s("sawtooth").lpf(flow).lpq(7.5).distort(0.55).crush(6).decay(0.1).sustain(0.04).delay(0.32).delaytime(0.1875).pan(sine.slow(2)).gain(0.46)]
).orbit(2)

// 2. Mainframe Corrupt Sub & Stomp Bass (32-bar)
$: arrange(
  [8, note("<c#1 c#1 a0 g#0 c#1 b0 a0 g#0>").s("supersaw").lpf(380).distort(0.4).attack(0.4).sustain(0.9).room(0.7).gain(0.62)],
  [8, note("<[c#1 c#2]*8 [b0 b1]*8 [a0 a1]*8 [g#0 g#1 b0 g#1 c1 g#1 d#1 g#1]*2>").s("supersaw").lpf(flow).lpq(5.5).distort(0.66).crush(7).decay(0.13).sustain(0.25).gain(0.72)],
  [8, note("<a0 a0 b0 b0 c#1 c#1 g#0 g#0*8>").s("supersaw").lpf(saw.range(260, 2600).slow(8)).distort(0.48).attack(0.15).sustain(0.85).gain(0.66)],
  [8, note("<[c#1 c#1 c#2 c#1]*4 [a0 a0 a1 a0]*4 [e1 e1 e2 e1]*4 [g#0 g#1 a0 a1 b0 b1 d#1 g#1]*2>").s("supersaw").lpf(flow).lpq(6).distort(0.72).crush(6).decay(0.11).sustain(0.26).gain(0.76)]
).orbit(2)

// 3. Cold Blue-Screen Orchestral Brass Chords
$: arrange(
  [8, note("<[c#2,g#2,e3] [c#2,g#2,d#3] [a1,e2,c#3] [g#1,d#2,c3]>").s("supersaw").lpf(650).attack(0.6).sustain(0.88).release(1.4).room(0.88).gain(0.34)],
  [8, note("<[c#2,g#2,e3] [b1,f#2,d#3] [a1,e2,c#3] [g#1,d#2,c3]>").s("supersaw").lpf(flow).attack(0.2).sustain(0.84).release(0.8).room(0.72).gain(0.32)],
  [8, note("<[a1,e2,c#3,e3] [b1,f#2,d#3,f#3] [c#2,g#2,e3,g#3] [g#1,d#2,c3,g#3]>").s("supersaw").lpf(saw.range(420, 3400).slow(8)).attack(0.45).sustain(0.9).release(1.2).room(0.9).gain(0.38)],
  [8, note("<[c#2,g#2,e3,c#4] [a1,e2,c#3,a3] [e2,b2,g#3,e4] [g#1,d#2,c3,g#3]>").s("supersaw").lpf(flow).distort(0.26).attack(0.14).sustain(0.88).release(0.9).room(0.78).gain(0.38)]
).orbit(2)

// 4. Stuttering Arena Glitch Drums
$: arrange(
  [4, silence],
  [4, s("<[bd ~ ~ ~ bd ~ ~ ~] [bd ~ ~ bd*2 ~ ~ bd ~]>").distort(0.3).gain(1.04)],
  [8, s("<[bd*4] [bd ~ bd*2 bd ~ ~ bd ~] [bd*4] [bd bd bd*2 bd*4]>").distort(0.32).gain(1.16)],
  [6, s("bd ~ ~ ~ ~ ~ ~ ~").lpf(260).gain(0.96)],
  [2, s("<[bd*4] [bd bd bd*2 bd*4]>").distort(0.36).gain(1.18)],
  [8, s("<[bd*4] [bd*4] [bd ~ bd*2 bd ~ bd ~ bd] [bd bd bd*2 bd*4]>").distort(0.36).gain(1.18)]
).duck("2").duckdepth(0.84).duckattack(0.1)

$: arrange(
  [4, s("~ ~ rim*2 ~ ~ ~ ~ ~").crush(5).room(0.84).gain(0.36)],
  [4, s("~ ~ rim*3 ~ ~ rim ~ [sd,cp]").crush(5).room(0.7).gain(0.56)],
  [8, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 [sd,cp]*2]>").crush(6).room(0.46).gain(0.86)],
  [6, s("~ ~ ~ rim*2").crush(4).delay(0.45).delaytime(0.375).room(0.88).gain(0.38)],
  [2, s("<[~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]>").crush(6).room(0.45).gain(0.88)],
  [8, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*3 [sd,cp]] [sd*4 [sd,cp]*4]>").distort(0.2).crush(6).room(0.44).gain(0.9)]
)
$: arrange(
  [8, silence],
  [8, s("hh*16").hpf(4600).crush(5).gain(0.24)],
  [8, s("[hh ~ hh*3 ~ hh*2 ~ hh*4]").hpf(4800).crush(4).gain(0.2)],
  [8, s("hh*16").hpf(4800).crush(4).gain(0.26)]
)
