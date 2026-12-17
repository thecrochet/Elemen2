setcps(108/60/4)
const flow = slider(1550, 320, 5200)

// 1. Base Pulse: Warm nostalgic dreamwave 8th bass (8-bar)
$: note(`<
  f1*8 g1*8 a1*8 a1*8
  f1*8 g1*8 c2*8 e1*8
>`).s("sawtooth").lpf(flow).lpq(2).decay(0.24).sustain(0.35).room(0.48).gain(0.58).orbit(2)

// 2. Drive: Soft classic 80s synthpop kick + dreamy washed clap/snare
$: s("bd*4").lpf(380).gain(0.92).duck("2").duckdepth(0.64).duckattack(0.15)
$: s("~ [sd,cp] ~ [sd,cp]").lpf(3200).room(0.76).gain(0.58)

// 3. Shimmering Dreamwave Arp: Warm 80s neon sunset cascade
$: note(`<
  [f3 a3 c4 e4 g4 e4 c4 a3] [g3 b3 d4 f4 g4 f4 d4 b3]
  [a3 c4 e4 g4 b4 g4 e4 c4] [a3 c4 e4 a4 g4 e4 c4 a3]
  [f3 a3 c4 e4 g4 e4 c4 a3] [g3 b3 d4 g4 b4 g4 d4 b3]
  [c4 e4 g4 b4 d5 b4 g4 e4] [e3 g3 b3 d4 g4 d4 b3 g3]
>`).s("triangle").lpf(flow).attack(0.012).decay(0.26).sustain(0).release(0.35)
  .delay(0.55).delaytime(0.375).delayfeedback(0.48).room(0.82).pan(sine.slow(5)).gain(0.48).orbit(2)

// 4. Gate / Checkpoint Layer: Glowing bittersweet 'Real Hero' melody
$: note(`<
  [a4 ~ ~ g4 ~ e4 ~ ~] [b4 ~ ~ a4 ~ g4 ~ ~]
  [e5 ~ ~ d5 ~ c5 ~ ~] [~ ~ b4 ~ a4 ~ g4 ~]
  [a4 ~ ~ c5 ~ e5 ~ ~] [d5 ~ ~ b4 ~ g4 ~ ~]
  [e5 ~ ~ ~ g5 ~ e5 ~] [d5 ~ ~ ~ ~ ~ ~ ~]
>`).s("supersaw").lpf(flow).lpq(1.5).attack(0.06).decay(0.45).sustain(0.32).release(0.75)
  .delay(0.5).delaytime(0.375).room(0.86).gain(0.34).orbit(2)

// 5. Flow Overdrive: Silky airy 8th/16th hi-hats
$: s("hh*8").hpf(6200).room(0.6).gain(0.18)
