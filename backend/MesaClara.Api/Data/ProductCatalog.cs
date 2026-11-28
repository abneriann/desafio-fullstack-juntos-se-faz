using MesaClara.Api.Models;

namespace MesaClara.Api.Data;

public static class ProductCatalog
{
    public static IReadOnlyList<Product> Products { get; } = Array.AsReadOnly(new Product[]
    {
        new("agenda-clara", "Agenda Clara", "Planner diário para organizar tarefas e prioridades.", 1900),
        new("ritmo-semanal", "Ritmo Semanal", "Planejamento semanal com espaço para metas e hábitos.", 2900),
        new("mesa-completa", "Mesa Completa", "Kit com planner diário, planejamento semanal e páginas de anotações.", 3900)
    });

    public static Product? FindById(string? id)
    {
        return Products.FirstOrDefault(product => product.Id == id);
    }
}
