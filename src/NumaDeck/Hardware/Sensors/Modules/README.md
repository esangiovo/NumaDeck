# Modules of PawnIO

Small signed programs that the [PawnIO](https://pawnio.eu) driver runs to read the sensors. They come unchanged from the
[release 0.2.9 of PawnIO.Modules](https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.9), where the source code is, under the LGPL 2.1
(see COPYING). The driver refuses any module without the signature of its author.

| File | What NumaDeck reads with it |
| --- | --- |
| IntelMSR.bin | Temperature of Intel processors |
| AMDFamily17.bin | Temperature of AMD Ryzen, Threadripper and EPYC processors |
| SmbusI801.bin | Temperature of the memory modules on Intel motherboards |
| SmbusPIIX4.bin | Temperature of the memory modules on AMD motherboards |
| SmbusIntelSkylakeIMC.bin | The same on X299 motherboards |
