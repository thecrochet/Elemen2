// Used by VFX_DustPlume.vfx in the Initialize block "Dust Column".
// A plume looks like one moment of a music spectrogram: a row of thin columns, side by side on top of the prop.
// Each column is a "frequency" with its own loudness = how high its specks climb.
// position, propSize and plumeSeed come from DustPlumes.cs, once per plume.

// INITIALIZE: one speck chooses its column, its height, and how long it waits before it leaves.
//   height  = how high the quiet (x) and the loud (y) columns climb, in world units
//   drag    = the same number as the Drag block: total climb = first speed / drag
//   spread  = the specks leave one after the other during this time (seconds), so the plume grows instead of popping
//   columns = number of columns across the prop
void DustColumn(inout VFXAttributes attributes, in float2 height, in float drag, in float spread, in float columns)
{
    float column = floor(VFXRAND * columns);
    float across = (column + 0.5) / columns * 2.0 - 1.0;                                        // -1 = left side, 1 = right side
    float loud = frac(sin(column * 12.9898 + attributes.plumeSeed * 78.233) * 43758.5453);      // a new song for each plume
    loud = loud * (1.0 - 0.5 * across * across);                                                // the middle is the loudest

    float climb = VFXRAND;
    climb = climb * sqrt(climb);                                                                // more specks low than high: a dense foot, a thin top

    float3 halfSize = attributes.propSize * 0.5;
    attributes.position.x += (across + (VFXRAND + VFXRAND - 1.0) * 0.7 / columns) * halfSize.x;
    attributes.position.y += VFXRAND * 1.5;                                                     // position = the foot of the plume
    attributes.position.z += (VFXRAND * 2.0 - 1.0) * halfSize.z;

    attributes.launch = lerp(height.x, height.y, loud) * climb * drag;
    attributes.age = -spread * VFXRAND;                                                         // a negative age = still waiting, and invisible
}
