// Used by VFX_DustPlume.vfx, in the Update block "Dust Launch". (One file per block: Initialize and Update do not know the same attributes.)
// The wait is over, the speck leaves. (Drag, Force and Turbulence are normal blocks of the graph.)
void DustLaunch(inout VFXAttributes attributes)
{
    if (attributes.age < 0.0)
    {
        attributes.velocity = float3(0.0, 0.0, 0.0);
    }
    else if (attributes.launch > 0.0)
    {
        attributes.velocity.y += attributes.launch;
        attributes.launch = 0.0;
    }
}
