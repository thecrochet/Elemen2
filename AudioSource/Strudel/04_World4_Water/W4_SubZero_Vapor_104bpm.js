setcps(104/60/4)
const flow = slider(1050, 200, 3800)

// 1. Condensation Vapor Pads (Warm, misty, drifting stereo clouds across 16 bars)
$: note(`<
  [f#2,c#3,a3,e4] [f#2,c#3,a3,e4] [d2,a2,f#3,c#4] [d2,a2,f#3,c#4]
  [b1,f#2,d3,a3] [b1,f#2,d3,a3] [c#2,g#2,e3,b3] [c#2,g#2,e#3,b3]
  [a2,e3,c#4,g#4] [e2,b2,g#3,e4] [d2,a2,f#3,c#4] [f#2,c#3,a3,e4]
  [b1,f#2,d3,a3] [d2,a2,f#3,c#4] [c#2,g#2,e3,b3] [f#2,c#3,a3,e4]
>`).s("supersaw").lpf(sine.range(320, 1450).slow(8)).lpq(1.6)
  .attack(0.65).sustain(0.85).release(1.6).room(0.92).gain(0.3).orbit(2)

// 2. Deep Frozen Sub-Bass (Slow sustained chill -> Hypnotic 8th coolant pulse)
$: note(`<
  [f#1] [f#1] [d1] [d1]
  [b0*8] [b0*8] [c#1*8] [c#1*4 e1*4]
  [a0*8] [e1*8] [d1*8] [f#1*8]
  [b0 b1]*4 [d1 d2]*4 [c#1 c#2]*4 [f#1*8]
>`).s("sawtooth").lpf(flow).lpq(2.2).decay(0.24).sustain(0.38).room(0.55).gain(0.6).orbit(2)

// 3. Drive: Cold Submerged Heartbeat + Washed Ice-Rim Snare
$: s(`<
  [~] [~] [bd ~ ~ ~ ~ ~ ~ ~] [bd ~ ~ ~ bd ~ ~ ~]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd*4] [bd*4] [bd ~ bd ~ bd*2 ~ bd ~]
>`).lpf(280).gain(0.98).duck("2").duckdepth(0.68).duckattack(0.18)

$: s(`<
  [~ ~ ~ rim] [~ ~ ~ ~] [~ ~ rim ~] [~ rim ~ sd]
  [~ [sd,rim] ~ sd] [~ [sd,rim] ~ sd] [~ [sd,rim] ~ sd] [~ [sd,rim] ~ [sd,rim]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*2 rim*2]
>`).lpf(2100).room(0.88).gain(0.56)

// 4. Razor-Cold Ice Crystal Plucks (High glassy droplets cutting through the warm vapor)
$: note(`<
  [f#5 ~ c#5 ~ ~ a5 ~ e5] [~ ~ c#5 ~ f#5 ~ ~ ~] [d5 ~ a4 ~ ~ f#5 ~ c#5] [~ ~ a4 ~ d5 ~ ~ ~]
  [d5 b4 f#4 d4]*2 [a5 f#5 d5 b4]*2 [g#5 e5 c#5 g#4]*2 [b5 g#5 e#5 c#5]*2
  [e5 c#5 a4 e4]*2 [b5 g#5 e5 b4]*2 [f#5 d5 a4 f#4]*2 [e5 c#5 a4 f#4]*2
  [f#5 ~ d5 ~ b5 ~ f#5 ~] [a5 ~ f#5 ~ d5 ~ a5 ~] [g#5 ~ e5 ~ c#5 ~ b5 ~] [a5 ~ f#5 ~ c#5 ~ f#5 ~]
>`).s("sine").attack(0.005).decay(0.24).sustain(0).release(0.65)
  .delay(0.7).delaytime(0.375).delayfeedback(0.58).room(0.94).pan(sine.slow(5)).gain(0.4).orbit(2)

// 5. Condensation Steam Hiss Hats (Soft filtered vapor mist)
$: s("[~ hh hh oh]*4").bpf(sine.range(2400, 6200).slow(6)).room(0.82).gain(0.18)
