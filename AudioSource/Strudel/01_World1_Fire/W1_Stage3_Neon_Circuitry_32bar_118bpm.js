setcps(118/60/4)
const flow = slider(1950, 320, 6800)

// 1. Relay Clock & Staccato Electro-Funk Chords (Unique chopped rhythmic signature)
$: arrange(
  [8, note("<[f#3,a3,c#4,e4] [e3,g#3,b3,e4] [d3,f#3,a3,c#4] [c#3,e3,g#3,b3]>")
        .struct("x ~ ~ x ~ ~ x ~").s("triangle").lpf(flow).lpq(3).decay(0.16).sustain(0.02).delay(0.42).delaytime(0.375).room(0.75).gain(0.42)],
  [8, note("<[f#3,a3,c#4] [a3,c#4,e4] [d3,f#3,a3] [c#3,e#3,g#3]>")
        .struct("x ~ x ~ ~ x ~ x").s("supersaw").lpf(flow).lpq(4.5).distort(0.34).crush(7).decay(0.13).sustain(0.03).room(0.48).gain(0.4)],
  [8, note("<[d3,f#3,a3,c#4,e4] [e3,g#3,b3,d4,f#4] [f#3,a3,c#4,e4] [a2,c#3,e3,b3]>")
        .s("supersaw").lpf(sine.range(380, 2600).slow(8)).attack(0.6).sustain(0.88).release(1.4).room(0.92).gain(0.34)],
  [8, note("<[a3,c#4,e4,a4] [e3,g#3,b3,e4] [f#3,a3,c#4,f#4] [d3,f#3,a3,d4]>")
        .struct("x ~ ~ x ~ x ~ ~").s("supersaw").lpf(flow).lpq(3.5).distort(0.28).decay(0.24).sustain(0.1).delay(0.35).delaytime(0.25).room(0.65).gain(0.42)]
).orbit(2)

// 2. Funk-Slap & Broken-Beat Voltage Bass (Totally different rhythmic feel from Fire's 8ths)
$: arrange(
  [8, note("<[f#1 ~ ~ ~ f#2 ~ ~ ~] [e1 ~ ~ ~ e2 ~ ~ ~] [d1 ~ ~ ~ d2 ~ ~ ~] [c#1 ~ ~ ~ ~ ~ e1 ~]>")
        .s("sawtooth").lpf(520).lpq(3.5).decay(0.26).sustain(0.12).room(0.5).gain(0.64)],
  [8, note("<[f#1 ~ f#2 ~ ~ f#1 a1 ~ f#1 ~ ~ c#2 ~ b1 a1 ~] [a1 ~ a2 ~ ~ a1 c#2 ~ e1 ~ ~ g#1 ~ b1 a1 ~] [d1 ~ d2 ~ ~ d1 f#1 ~ a1 ~ ~ e1 ~ d1 c#1 ~] [c#1 ~ c#2 ~ ~ c#1 e#1 ~ g#1 ~ b1 ~ c#2 ~ ~ ~]>")
        .s("sawtooth").lpf(flow).lpq(6.8).distort(0.56).decay(0.1).sustain(0.08).gain(0.74)],
  [8, note("<d1 e1 f#1 a0 d1 e1 b0 c#1*4>")
        .s("sine").attack(0.35).sustain(0.86).release(1.1).gain(0.56)],
  [8, note("<[a1 ~ a2 ~ ~ a1 c#2 ~ e1 ~ ~ a1 ~ g#1 a1 ~] [e1 ~ e2 ~ ~ e1 g#1 ~ b1 ~ ~ e1 ~ d1 e1 ~] [f#1 ~ f#2 ~ ~ f#1 a1 ~ c#2 ~ ~ f#1 ~ e1 f#1 ~] [d1 ~ d2 ~ e1 ~ e2 ~ f#1 ~ a1 ~ c#2 ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(5.8).distort(0.58).decay(0.11).sustain(0.14).gain(0.74)]
).orbit(2)

// 3. Crystalline Grid Plucks & Triumphant Electric Lead
$: arrange(
  [8, note("<[~ c#5 ~ a4 ~ ~ f#4 ~] [~ b4 ~ g#4 ~ ~ e4 ~] [~ a4 ~ f#4 ~ ~ d4 ~] [~ g#4 ~ e4 ~ ~ c#4 ~]>")
        .s("sine").attack(0.008).decay(0.26).sustain(0).delay(0.62).delaytime(0.375).delayfeedback(0.54).room(0.88).pan(sine.slow(5)).gain(0.4)],
  [8, note("<[f#4 ~ a4 c#5 ~ ~ b4 a4] [e4 ~ a4 c#5 ~ ~ b4 g#4] [d4 ~ f#4 a4 ~ ~ g#4 f#4] [c#4 ~ e#4 g#4 ~ c#5 ~ ~] [f#4 ~ c#5 ~ b4 ~ a4 ~] [e4 ~ b4 ~ a4 ~ g#4 ~] [d4 ~ a4 ~ g#4 ~ f#4 ~] [g#4 ~ ~ ~ ~ ~ ~ ~]>")
        .s("sawtooth").lpf(flow).lpq(5.5).crush(7).decay(0.18).sustain(0.08).delay(0.38).delaytime(0.1875).pan(sine.slow(3)).gain(0.42)],
  [8, note("<[~ ~ e5 ~ ~ ~ c#5 ~] [~ ~ f#5 ~ ~ ~ b4 ~] [~ ~ a5 ~ ~ ~ e5 ~] [~ ~ c#6 ~ ~ ~ a5 ~] [~ ~ d5 ~ ~ a4 ~ f#5] [~ ~ e5 ~ ~ b4 ~ g#5] [~ ~ f#5 ~ ~ c#5 ~ a5] [~ ~ g#5 ~ b5 ~ e6 ~]>")
        .s("sine").attack(0.01).decay(0.34).sustain(0).release(0.85).delay(0.7).delaytime(0.5).delayfeedback(0.58).room(0.94).pan(sine.slow(4)).gain(0.42)],
  [8, note("<[e5 ~ ~ c#5 ~ a4 ~ e5] [b4 ~ ~ g#4 ~ e4 ~ ~] [c#5 ~ ~ a4 ~ f#4 ~ c#5] [d5 ~ ~ f#5 ~ e5 ~ ~] [a5 ~ ~ e5 ~ c#5 ~ a4] [b5 ~ ~ g#5 ~ e5 ~ ~] [c#6 ~ ~ a5 ~ f#5 ~ a5] [b5 ~ ~ ~ e6 ~ ~ ~]>")
        .s("supersaw").lpf(flow).lpq(4).distort(0.22).attack(0.015).decay(0.34).sustain(0.24).release(0.55).delay(0.45).delaytime(0.375).room(0.72).gain(0.42)]
).orbit(2)

// 4. Electro-Funk Broken Drums & Relay Spark Percussion
$: arrange(
  [4, s("[~ rim ~ ~ ~ ~ rim*2 ~]").bpf(2600).crush(6).delay(0.4).delaytime(0.375).room(0.8).gain(0.32)],
  [4, s("bd ~ ~ ~ ~ ~ bd ~").lpf(300).gain(0.92)],
  [8, s("<[bd ~ ~ bd ~ ~ ~ ~ bd ~ bd ~ ~ ~ ~ ~] [bd ~ ~ bd ~ ~ bd ~ ~ ~ bd ~ ~ bd ~ ~] [bd ~ ~ bd ~ ~ ~ ~ bd ~ bd ~ ~ ~ ~ ~] [bd ~ bd ~ ~ ~ bd ~ ~ ~ bd*2 ~ bd*2 ~ ~ ~]>").distort(0.26).gain(1.14)],
  [6, silence],
  [2, s("<[bd ~ ~ bd ~ ~ bd ~] [bd ~ bd ~ bd*2 bd*2]>").distort(0.28).gain(1.12)],
  [8, s("<[bd ~ ~ bd ~ ~ bd ~ bd ~ ~ bd ~ ~ bd ~] [bd ~ ~ bd ~ ~ ~ ~ bd ~ bd ~ ~ bd ~ ~] [bd ~ ~ bd ~ ~ bd ~ bd ~ ~ bd ~ ~ bd ~] [bd ~ bd ~ bd*2 ~ bd*2 ~ ~ ~ ~ ~ bd*4]>").distort(0.28).gain(1.16)]
).duck("2").duckdepth(0.8).duckattack(0.1)

$: arrange(
  [4, silence],
  [4, s("~ ~ ~ rim ~ ~ rim*2 ~").lpf(2400).crush(6).room(0.75).gain(0.38)],
  [8, s("<[~ ~ ~ ~ [sd,cp] ~ ~ rim ~ ~ ~ ~ [sd,cp] ~ rim*2 ~] [~ ~ ~ ~ [sd,cp] ~ rim ~ ~ ~ ~ ~ [sd,cp] ~ ~ ~]>").crush(6).room(0.44).gain(0.84)],
  [6, s("~ ~ ~ rim ~ ~ ~ ~").lpf(1900).delay(0.45).delaytime(0.375).room(0.88).gain(0.3)],
  [2, s("<[~ [sd,cp] ~ [sd,cp]] [rim*4 [sd,cp]*4]>").crush(6).room(0.48).gain(0.84)],
  [8, s("<[~ ~ ~ ~ [sd,cp] ~ ~ rim ~ ~ ~ ~ [sd,cp] ~ rim*2 ~] [~ ~ ~ ~ [sd,cp] ~ ~ ~ ~ ~ ~ ~ [sd,cp]*4]>").crush(6).room(0.46).gain(0.86)]
)

$: arrange(
  [8, silence],
  [8, s("[hh oh hh rim hh hh oh hh]*2").hpf(5000).crush(6).gain(0.24)],
  [8, s("hh*8").bpf(sine.range(2200, 7200).slow(4)).room(0.72).gain(0.16)],
  [8, s("[hh hh oh rim]*4").hpf(5000).crush(5).gain(0.25)]
)
