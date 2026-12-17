setcps(132/60/4)
const flow = slider(1750, 260, 6200)

// 1. Frozen Kernel Bass (Stuttering corrupted C# Minor 16-Bar)
$: note(`<
  [c#1*4 ~ ~ ~] [c#1*4 ~ ~ g#0] [a0*4 ~ ~ ~] [g#0*4 ~ b0 g#0]
  [c#1 c#2 ~ c#1 ~ c#1 e1 d#1] [c#1 c#2 ~ c#1 ~ b0 g#0 b0] [a0 a1 ~ a0 ~ a0 b0 a0] [g#0 g#1 ~ g#0 b0 c#1 d#1 g#1]
  [e1 e2]*8 [b0 b1]*8 [f#1 f#2]*8 [c#1 c#2 b0 b1]*4
  [a0 a1 a0 a1]*4 [b0 b1 b0 b1]*4 [c#1 c#2 e1 c#2]*4 [g#0 g#1 a0 a1 b0 b1 d#1 g#1]*2
>`).s("supersaw").lpf(flow).lpq(6).distort(0.62).crush(6)
  .decay(0.14).sustain(0.26).gain(0.7).orbit(2)

// 2. Drive: Skipping Broken-CD Kick + Glitch-Stuttered Snare
$: s(`<
  [bd ~ ~ ~ ~ ~ ~ ~] [bd ~ ~ bd*2 ~ ~ ~ ~] [bd ~ ~ ~ bd ~ ~ ~] [bd*4]
  [bd*4] [bd ~ bd*2 bd ~ ~ bd ~] [bd*4] [bd bd bd*2 bd*4]
  [bd*4] [bd*4] [bd*4] [bd*4]
  [bd*4] [bd ~ bd*2 bd ~ bd ~ bd] [bd*4] [bd bd bd*2 bd*4]
>`).distort(0.32).gain(1.12).duck("2").duckdepth(0.82).duckattack(0.1)

$: s(`<
  [~ ~ rim*3 ~] [~ ~ ~ rim*2] [~ ~ [sd,cp] ~] [~ rim*2 sd*2 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*2 [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] sd*4 [sd,cp]*2]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] rim*3 [sd,cp]]
  [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [~ [sd,cp] ~ [sd,cp]] [sd*4 [sd,cp]*4]
>`).crush(6).room(0.45).gain(0.84)

// 3. Blue-Screen Error Pad (Cold clinical cobalt chords)
$: note(`<
  [c#3,g#3,d#4] [c#3,g#3,e4] [a2,e3,b3] [g#2,d#3,b3]
  [c#3,g#3,e4] [b2,f#3,d#4] [a2,e3,c#4] [g#2,d#3,c4]
  [e3,b3,g#4] [b2,f#3,d#4] [f#2,c#3,a3] [c#3,g#3,e4]
  [a2,e3,c#4] [b2,f#3,d#4] [c#3,g#3,e4] [g#2,d#3,c4,g#4]
>`).s("supersaw").lpf(flow).lpq(2.5).attack(0.25).sustain(0.85).release(0.8).room(0.8).gain(0.3).orbit(2)

// 4. Error-Beep & Glitch-Lead Melody (Starts as OS error pings -> Becomes epic corrupted theme)
$: note(`<
  [g#5 ~ ~ ~ ~ ~ ~ ~] [~ ~ g#5 g#5 ~ ~ ~ ~] [e5 ~ ~ ~ ~ ~ ~ ~] [d#5 ~ ~ ~ c5 ~ ~ ~]
  [c#5 ~ e5 g#5 ~ f#5 e5 d#5] [b4 ~ d#5 f#5 ~ e5 d#5 b4] [a4 ~ c#5 e5 ~ d#5 c#5 a4] [g#4 ~ ~ c5 d#5 ~ g#5 ~]
  [g#5 ~ ~ b5 ~ g#5 ~ e5] [f#5 ~ ~ b5 ~ f#5 ~ d#5] [a5 ~ ~ f#5 ~ c#5 ~ a4] [g#5 ~ ~ ~ e5 ~ ~ ~]
  [e5 c#5 a4 e5]*2 [f#5 d#5 b4 f#5]*2 [g#5 e5 c#5 g#5]*2 [g#5 f#5 e5 d#5 c5 d#5 f#5 g#5]
>`).s("sawtooth").lpf(flow).lpq(6.5).crush(6).decay(0.22).sustain(0.15)
  .delay(0.38).delaytime(0.25).delayfeedback(0.5).pan(sine.slow(3)).gain(0.38).orbit(2)

// 5. Static Data-Corruption Hats
$: s(`<
  [hh ~ hh*3 ~ hh ~ ~ hh] [hh*2 ~ hh*4 ~ ~ hh*2 ~] [hh*8] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
  [hh*16] [hh*16] [hh*16] [hh*16]
>`).hpf(4600).crush(4).gain(0.24)
