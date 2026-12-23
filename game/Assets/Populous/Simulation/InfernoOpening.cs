using System;
using System.IO;

namespace PopulousRemake
{
    // Inferno's three CP scripts enable wood collection and construction in their turn-zero block.
    // Their first SET_DRUM_TOWER_POS uses two constants from the script field table.
    internal sealed partial class InfernoOpening
    {
        internal readonly Tribe Owner;
        internal readonly int TowerX, TowerZ;
        private byte[] header;
        internal (int x,int z) Marker(int index) => (header[100+2*index]/2,header[101+2*index]/2);
        internal DwellingSite PendingSite;
        internal int NextDecision;
        internal int NextProjectTurn = 73;
        internal int BoatyardSearch = -1, BoatyardX, BoatyardZ;
        internal DwellingSite HomeTower;
        internal int HomeTowerSearch=-1, HomeTowerFacing;
        internal int VillageModel, VillageX, VillageZ, VillageFacing, VillageIndex;
        internal readonly int[] VillageRetry=new int[9];
        internal int NextConvert = 74;
        internal bool SeekingWildmen=true;
        internal int PauseConvertAbove, ResumeConvertBelow;
        internal int ConvertPaymentTurn=-1;
        internal int WildExpansion, MaxWildExpansion, WildExpansionStep;
        internal int WildWalkUntil=-1, WildTargetX, WildTargetZ;

        private InfernoOpening(Tribe owner, int x, int z)
        {
            Owner = owner;
            TowerX = x;
            TowerZ = z;
            NextDecision = 41 - (int)owner;
        }

        internal static InfernoOpening[] Load(string levelDirectory)
        {
            byte[] header = File.ReadAllBytes(Path.Combine(levelDirectory, "levl2023.hdr"));
            if (header.Length < 184 || header[88] != 4) throw new InvalidDataException("Expected the four-player Inferno header and its tactical markers.");
            var result = new InfernoOpening[3];
            for (int i = 1; i <= 3; i++)
            {
                int script = header[88 + i];
                byte[] bytes = File.ReadAllBytes(Path.Combine(levelDirectory, $"cpscr{script:000}.dat"));
                int Word(int word) => bytes[2 * word] | bytes[2 * word + 1] << 8;
                if (bytes.Length < 12288 || Word(0) != 12 || Word(10) != 1006 || Word(11) != 1069 ||
                    Word(18) != 1028 || Word(19) != 1022 || Word(21) != 1029 || Word(22) != 1022)
                    throw new InvalidDataException($"Unrecognised Inferno opening in computer script {script}.");
                int Cell(int field)
                {
                    int at = 8192 + 8 * field;
                    if (field >= 512 || BitConverter.ToInt32(bytes, at) != 0)
                        throw new InvalidDataException("Expected a literal tower position in the Inferno opening.");
                    int raw = BitConverter.ToInt32(bytes, at + 4);
                    if ((uint)raw >= 256) throw new InvalidDataException("Tower position is outside the map.");
                    return ((raw >> 1) + 1) & 127;
                }
                result[i-1] = new InfernoOpening((Tribe)i, Cell(Word(12)), Cell(Word(13))) { header=header };
                result[i-1].ReadShamanOrders(bytes);
                result[i-1].ReadVillageOrders(bytes);
                result[i-1].ReadPatrols(bytes);
                result[i-1].ReadHousingBudget(bytes);
                result[i-1].ReadTowerOrders(bytes);
                result[i-1].ReadConvertOrders(bytes);
            }
            return result;
        }

        internal void UpdateWildSearch(int population)
        {
            if (population>PauseConvertAbove) SeekingWildmen=false;
            else if (population<ResumeConvertBelow) SeekingWildmen=true;
        }

        private void ReadConvertOrders(byte[] script)
        {
            int Word(int i)=>BitConverter.ToUInt16(script,2*i);
            int Value(int f)=>BitConverter.ToInt32(script,8196+8*f);
            int Kind(int f)=>BitConverter.ToInt32(script,8192+8*f);
            if (Word(53)!=1007 || Word(54)>=512 || Word(55)>=512 || Kind(Word(54))!=2 || Value(Word(54))!=1000 || Kind(Word(55))!=0)
                throw new InvalidDataException("Missing Inferno wildman search extent.");
            WildExpansion=Value(Word(55));
            // IF MY_NUM_PEOPLE > n / < n, followed by DO STATE_SHAMAN_GET_WILDS OFF / ON.
            for (int i=1;i<4088 && Word(i)!=1019;i++)
            {
                if (Word(i)==1000 && Word(i+1)==1013 && Word(i+2)==Word(54) && Word(i+4)==1003 &&
                    Word(i+5)==1008 && Word(i+6)==Word(54) && Word(i+3)<512 && Word(i+7)<512 && Kind(Word(i+3))==0 && Kind(Word(i+7))==0)
                {
                    MaxWildExpansion=Value(Word(i+3));
                    WildExpansionStep=Value(Word(i+7));
                }
                if (Word(i)!=1000 || Word(i+4)!=1003 || Word(i+5)!=1006 || Word(i+6)!=1030) continue;
                int n=Word(i+3), people=Word(i+2);
                if (n>=512 || people>=512 || Kind(n)!=0 || Kind(people)!=2 || Value(people)!=1) continue;
                if (Word(i+1)==1012 && Word(i+7)==1023) PauseConvertAbove=Value(n);
                if (Word(i+1)==1013 && Word(i+7)==1022) ResumeConvertBelow=Value(n);
            }
            if (ResumeConvertBelow<=0 || PauseConvertAbove<ResumeConvertBelow || MaxWildExpansion<WildExpansion || WildExpansionStep<=0)
                throw new InvalidDataException("Missing Inferno wildman recruitment conditions.");
        }
    }
}
