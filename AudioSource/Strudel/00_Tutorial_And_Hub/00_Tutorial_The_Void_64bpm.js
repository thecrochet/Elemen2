setcps(64/60/4)
const wake = slider(260, 120, 1200)

// 1. Computer Running: Muffled CRT / power-supply hum (constant low floor)
$: note("a1")
  .s("sine").gain(0.24)
$: note("[a1,e2]")
  .s("sawtooth").lpf(sine.range(75, 155).slow(11)).lpq(3)
  .gain(0.18).room(0.7)

// 2. Dark Hardware: Faint, sporadic data-bus ticks surrounded by silence
$: s(`<
  [~ ~ ~ ~ ~ ~ ~ ~] [~ ~ rim ~ ~ ~ ~ ~]
  [~ ~ ~ ~ ~ ~ ~ ~] [~ ~ ~ ~ ~ rim*2 ~ ~]
  [~ ~ ~ ~ ~ ~ ~ ~] [~ ~ ~ ~ ~ ~ ~ ~]
  [~ rim ~ ~ ~ ~ ~ ~] [~ ~ ~ ~ ~ ~ ~ ~]
>`).bpf(1400).crush(5).delay(0.45).delaytime(0.375).room(0.85).gain(0.14)

// 3. Uncertainty: Lonely muffled notes with long silences between them (8-bar = 30s)
$: note(`<
  [~] [e3 ~ ~ ~] [~] [f3 ~ ~ ~]
  [~] [~] [b3 ~ ~ a3] [~]
>`).s("triangle").lpf(wake).lpq(2)
  .attack(0.25).decay(1.2).sustain(0.1).release(2.2)
  .delay(0.6).delaytime(0.5).delayfeedback(0.55).room(0.92).gain(0.32)

// 4. Optional (delete "_" to test): Warm gold swell when crossing Gate_Base
_$: note("<[a2,e3,b3] [a2,e3,c4]>").slow(2)
  .s("supersaw").lpf(650).attack(1.2).release(2.5).room(0.9).gain(0.22)
