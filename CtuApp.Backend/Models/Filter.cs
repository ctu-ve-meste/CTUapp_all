using System.Reflection.Metadata;

namespace CtuApp.Backend.Models;
public class Filter
{
    public int Id { get; set; } //primary key
    public string Name { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty; //Tímto se filtruje
    public DateTime From { get; set; } = DateTime.MinValue;
    public DateTime To { get; set; } = DateTime.MaxValue;
    public bool IsActive { get; set; } = false; //pro hard stop
}
