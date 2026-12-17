setcps(112/60/4)
const flow = slider(1400, 220, 4800)

// 1. Massive Recognizer Sub-Brass Bass (32-bar)
$: arrange(
  [8, note("<d1 d1 bb0 a0 d1 c1 bb0 a0>").s("supersaw").lpf(360).distort(0.35).attack(0.45).sustain(0.9).release(1.1).room(0.75).gain(0.66)],
  [8, note("<[d1 ~ d1 d2 ~ d1 f1 e1] [d1 ~ d1 d2 ~ c1 a0 c1] [bb0 ~ bb0 bb1 ~ bb0 c1 bb0] [a0 ~ a0 a1 c1 d1 e1 g1]>")
        .s("supersaw").lpf(flow).lpq(5).distort(0.64).decay(0.2).sustain(0.32).gain(0.74)],
  [8, note("<bb0 bb0 c1 c1 d1 d1 a0 a0*8>").s("sawtooth").lpf(saw.range(220, 1900).slow(8)).lpq(4.5).distort(0.42).attack(0.18).sustain(0.85).gain(0.66)],
  [8, note("<[d1 d1 d2 d1]*4 [bb0 bb0 bb1 bb0]*4 [f1 f1 f2 f1]*4 [a0 a1 c1 a1 e1 a1 g1 a1]*2>")
        .s("supersaw").lpf(flow).lpq(6).distort(0.7).decay(0.16).sustain(0.3).gain(0.76)]
).orbit(2)

// 2. Monumental Orchestral Brass Pillars
$: arrange(
  [8, note("<[d2,a2,f3] [d2,a2,f3] [bb1,f2,d3] [a1,e2,c#3]>").s("supersaw").lpf(620).lpq(2).distort(0.22).attack(0.65).sustain(0.9).release(1.5).room(0.88).gain(0.38)],
  [8, note("<[d2,a2,f3] [c2,g2,e3] [bb1,f2,d3] [a1,e2,c#3]>").struct("x ~ ~ ~ ~ ~ x ~").s("supersaw").lpf(flow).lpq(3).distort(0.32).decay(0.42).sustain(0.15).room(0.65).gain(0.46)],
  [8, note("<[bb1,f2,d3,f3] [bb1,f2,d3,a3] [c2,g2,e3,g3] [c2,g2,e3,a3] [d2,a2,f3,a3] [d2,a2,f3,c4] [a1,e2,c#3,a3] [a1,e2,e3,a3]>")
        .s("supersaw").lpf(saw.range(400, 2800).slow(8)).lpq(2.5).attack(0.4).sustain(0.88).release(1.3).room(0.9).gain(0.38)],
  [8, note("<[d2,a2,f3,d4] [bb1,f2,d3,bb3] [f2,c3,a3,f4] [a1,e2,c#3,a3]>").s("supersaw").lpf(flow).lpq(3).distort(0.3).attack(0.16).sustain(0.86).release(1.0).room(0.78).gain(0.42)]
).orbit(2)

// 3. Modular Grid Ostinato (Security Scanner Pulse)
$: arrange(
  [8, note("<[d3 ~ a3 ~ f3 ~ ~ ~] [d3 ~ a3 ~ e3 ~ ~ ~] [bb2 ~ f3 ~ d3 ~ ~ ~] [a2 ~ e3 ~ c#3 ~ ~ ~]>")
        .s("triangle").lpf(1400).decay(0.26).sustain(0).delay(0.55).delaytime(0.375).room(0.85).gain(0.38)],
  [8, note("<[d3 f3 a3 d4]*4 [c3 e3 g3 c4]*4 [bb2 d3 f3 bb3]*4 [a2 c#3 e3 a3]*4>")
        .s("sawtooth").lpf(flow).lpq(6).distort(0.38).decay(0.13).sustain(0).delay(0.32).delaytime(0.25).gain(0.38)],
  [8, note("<[~ ~ d5 ~ ~ ~ a4 ~] [~ ~ f5 ~ ~ ~ d5 ~] [~ ~ e5 ~ ~ ~ c5 ~] [~ ~ g5 ~ ~ ~ e5 ~]>")
        .s("sine").decay(0.4).sustain(0).delay(0.68).delaytime(0.5).delayfeedback(0.58).room(0.92).pan(sine.slow(5)).gain(0.38)],
  [8, note("<[d4 f4 a4 d5]*4 [bb3 d4 f4 bb4]*4 [f4 a4 c5 f5]*4 [a3 c#4 e4 a4]*4>")
        .s("sawtooth").lpf(flow).lpq(7).distort(0.42).crush(7).decay(0.12).sustain(0).delay(0.35).delaytime(0.25).pan(sine.slow(3)).gain(0.4)]
).orbit(2)

// 4. Heavy Arena Stomp Drums (32-Bar Arc)
$: arrange(
  [4, silence],
  [4, s("bd ~ ~ ~ ~ ~ bd ~").lpf(280).distort(0.25).gain(1.08)],
  [8, s("<[bd ~ ~ bd bd ~ ~ ~] [bd ~ ~ bd bd ~ bd ~] [bd ~ ~ bd bd ~ ~ ~] [bd ~ bd ~ bd*2 bd*2]>").distort(0.34).gain(1.18)],
  [6, s("bd ~ ~ ~ ~ ~ ~ ~").lpf(240).distort(0.2).gain(1.0)],
  [2, s("<[bd ~ bd ~ bd ~ bd ~] [bd*4]>").distort(0.36).gain(1.18)],
  [8, s("<[bd*4] [bd ~ ~ bd bd ~ bd ~] [bd*4] [bd bd bd*2 bd*4]>").distort(0.38).gain(1.2)]
).duck("2").duckdepth(0.84).duckattack(0.14)

$: arrange(
  [4, s("~ ~ rim ~ ~ ~ ~ ~").lpf(1800).crush(6).room(0.88).gain(0.36)],
  [4, s("~ ~ rim ~ ~ ~ rim*2 ~").lpf(2200).crush(6).room(0.82).gain(0.44)],
  [8, s("~ [sd,cp,rim] ~ [sd,cp]").lpf(3200).distort(0.22).room(0.58).gain(0.88)],
  [6, s("~ ~ ~ rim ~ ~ ~ ~").lpf(1600).delay(0.45).delaytime(0.375).room(0.9).gain(0.34)],
  [2, s("<[~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]>").lpf(3400).room(0.55).gain(0.88)],
  [8, s("<[~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]>").lpf(3400).distort(0.24).room(0.52).gain(0.9)]
)
$: arrange(
  [8, silence],
  [8, s("[hh ~ oh hh]*4").hpf(3600).crush(6).gain(0.24)],
  [8, silence],
  [8, s("hh*16").hpf(3800).crush(5).gain(0.26)]
)
