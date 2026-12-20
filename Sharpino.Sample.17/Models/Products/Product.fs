namespace Sharpino.Template.Models

open Sharpino.Template.Commons
open FsToolkit.ErrorHandling

    type Product =
        {
            ProductId: ProductId
            Name: string
            Materials: List<MaterialId * Quantity>
        }
        static member New (name: string) (materialsWithQuantities: List<MaterialId * Quantity>) =
            { ProductId = ProductId.New; Name = name; Materials = materialsWithQuantities }
                
        