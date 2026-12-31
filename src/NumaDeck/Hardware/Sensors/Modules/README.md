# Modules of PawnIO

Small signed programs that the [PawnIO](https://pawnio.eu) driver runs to read the sensors. They come unchanged from the
[release 0.2.12 of PawnIO.Modules](https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12), where the source code is, under the LGPL 2.1
(see COPYING). The driver refuses any module without the signature of its author.

| File | What NumaDeck reads with it |
| --- | --- |
| IntelMSR.bin | Temperature of Intel processors |
| AMDFamily17.bin | Temperature of AMD Ryzen, Threadripper and EPYC processors |
| AMDFamily10.bin | Temperature of AMD processors from before Ryzen: Phenom II, FX, Opteron and the A series |
| Nvidia.bin | Video memory and hottest point of NVIDIA cards |
| SmbusI801.bin | Temperature of the memory modules on Intel motherboards |
| SmbusPIIX4.bin | Temperature of the memory modules on AMD motherboards |
| SmbusNCT6793.bin | The same on boards that use a Nuvoton chip for it |
| SmbusIntelSkylakeIMC.bin | The same on X299 motherboards |
