using ASToolkit.Formats;
using static ASToolkit.Formats.KnownObject;

namespace ASToolkit.Generation.Model;

internal static class FurnishingObjectExtensions
{
    extension(KnownObject id)
    {
        public KnownObject MonsterFamily => id is >= Slug and <= RedTankWeaponMonster ? (KnownObject)((int)id / 10 * 10) : id;

        public PieceFamily? Family => id switch
        {
            Table => PieceFamily.Table,
            Chair or NewChair => PieceFamily.Chair,
            KnownObject.Monitor or MonitorDead or Computer or ComputerDead => PieceFamily.Computer,
            Cabinet => PieceFamily.Cabinet,
            Shelves => PieceFamily.Shelf,
            Crate => PieceFamily.Crate,
            Boxes => PieceFamily.Boxes,
            Barrel or RadioactiveBarrel => PieceFamily.Barrel,
            Cylinder => PieceFamily.Cylinder,
            Container or Container2 or Container2Alt => PieceFamily.Container,
            Truck => PieceFamily.Truck,
            Missile => PieceFamily.Missile,
            TestTubes or LabEquipment or ExperimentFlasks or RadioactiveFlask => PieceFamily.Labware,
            BigComputer => PieceFamily.Console,
            BioContainer => PieceFamily.Bank,
            Transformer or ElectricPanel or PetrolGenerator => PieceFamily.Machine,
            Plant => PieceFamily.Plant,
            WaterCylinder => PieceFamily.WaterCylinder,
            StreetLamp or Windows or Boards or Books or GymEquipment or Toilet or Telephone or RecordPlayer or TrashCan or Television => PieceFamily.Household,
            Generator => PieceFamily.Generator,
            DynamiteSite => PieceFamily.Site,
            _ => null
        };

        public bool IsCorpse => id is ScientistCorpse or SoldierCorpse;

        public bool IsAttached => id is EmbeddedShadow or SmallShadow or ZDummy;

        public bool IsWallMounted => id is KnownObject.Monitor or MonitorDead;
    }
}
