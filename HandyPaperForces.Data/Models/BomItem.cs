namespace HandyPaperForces.Models;

// One line of a HousePart's bill of materials. The component is exactly one of
// ComponentPart (a purchased Part) or ComponentHousePart (a nested sub-assembly).
public class BomItem
{
    public int Id { get; set; }

    public int HousePartId { get; set; }
    public HousePart? HousePart { get; set; }

    public int? ComponentPartId { get; set; }
    public Part? ComponentPart { get; set; }

    public int? ComponentHousePartId { get; set; }
    public HousePart? ComponentHousePart { get; set; }

    // Quantity of the component required to build ONE unit of the parent HousePart.
    public decimal Quantity { get; set; } = 1;
}
