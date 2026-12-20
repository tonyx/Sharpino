namespace Sharpino.Sample._15

open System
open Sharpino.Commons
open Sharpino.Core
open Sharpino
open FsToolkit.ErrorHandling
open System.Text.Json
open Sharpino.Sample._15.Commons.Definitions

module Enrollment =
    let enrollmentId = EnrollmentId (Guid.Parse("5b0bf9f7-2fe0-485e-88b5-94c978f4b399"))
    type Enrollment =
        { 
          CourseId: CourseId
          StudentId: StudentId
          EnrollmentDate: DateTime
        }
    type Enrollments =
        { EnrollmentId: EnrollmentId
          Enrollments: List<Enrollment>}
    with    
        member this.AddEnrollment enrollment =
            result
                {
                    return
                        {
                            this with
                                Enrollments = this.Enrollments @ [enrollment] 
                        }
                }
        
        
            
            
     
        