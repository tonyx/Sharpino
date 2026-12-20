namespace Sharpino.Template.Models
open Sharpino.Template.Commons
open FsToolkit.ErrorHandling
open System

    type State =
        | Added of DateTime
        | Started of DateTime
        | Completed of DateTime

    type Todo =
        { TodoId: TodoId
          Text: string
          PrivateData: string
          State: State }

        static member New text =
            { TodoId = TodoId.New
              Text = text
              PrivateData = "PrivateData" 
              State = Started DateTime.Now }

        member this.Activate (dateTime: DateTime) =
            result { 
                do!
                    match
                        this.State  with
                        | Added currentDateTime when currentDateTime.CompareTo dateTime < 0  -> Ok ()
                        | _ -> Error "Only added todo at earlier dateTime can be activated"
                return
                    {
                        this with
                            State = Started dateTime
                    }
            }

        member this.Complete dateTime =
            result {
                do!
                    match
                        this.State  with
                        | Started currentDateTime when currentDateTime.CompareTo dateTime < 0  -> Ok ()
                        | _ -> Error "Only active todo at earlier dateTime can be completed"
                return
                    {
                        this with
                            State = Completed dateTime
                    }
            }

        member this.UpdatePrivateData (privateData: string) =
            {
                this with
                    PrivateData = privateData
            } 
            |> Ok
        
        

