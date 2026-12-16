using System;
using System.Collections.Generic;
using System.Text;
using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Inspection
{
    public class NPCDataGenerator : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private static readonly string[] FirstNames =
        {
            "Viktor", "Marek", "Elena", "Tomasz", "Irina", "Dmitri", "Katya", "Pavel", "Nadia", "Anton"
        };

        private static readonly string[] LastNames =
        {
            "Kovacs", "Novak", "Petrov", "Volkov", "Sokolov", "Kaminski", "Orlov", "Moroz", "Kozlov", "Varga"
        };

        private static readonly string[] Countries =
        {
            "Acaristan", "Korsovia", "Velka", "Ostrava", "Zemlya"
        };

        private static readonly string[] VehicleModels =
        {
            "Sedan_Classic", "Pickup_Utility", "Van_Cargo", "Truck_Heavy"
        };

        private static readonly string[] StashLocations =
        {
            "Trunk", "Hood", "CargoBox"
        };

        public NPCData Generate(int currentDay)
        {
            var npc = new NPCData
            {
                fullName = $"{Pick(FirstNames)} {Pick(LastNames)}",
                country = Pick(Countries),
                passportNumber = GeneratePassportNumber(),
                registrationNumber = GeneratePlateNumber(),
                vehicleModelId = Pick(VehicleModels),
                vehicleColorIndex = UnityEngine.Random.Range(0, 6),
                entryReason = (EntryReason)UnityEngine.Random.Range(0, Enum.GetValues(typeof(EntryReason)).Length),
                isWantedSmuggler = UnityEngine.Random.value < (config ? config.wantedSmugglerChance : 0.2f)
            };

            string validExpiry = $"202{UnityEngine.Random.Range(7, 9)}-{UnityEngine.Random.Range(1, 13):00}-{UnityEngine.Random.Range(1, 28):00}";

            npc.passportFields.Add(MakeField(DocumentFieldType.FullName, npc.fullName));
            npc.passportFields.Add(MakeField(DocumentFieldType.Country, npc.country));
            npc.passportFields.Add(MakeField(DocumentFieldType.PassportNumber, npc.passportNumber));
            npc.passportFields.Add(MakeField(DocumentFieldType.ExpirationDate, validExpiry));
            npc.passportFields.Add(MakeField(DocumentFieldType.RegistrationNumber, npc.registrationNumber));
            npc.passportFields.Add(MakeField(DocumentFieldType.EntryReason, npc.entryReason.ToString()));

            float docErrChance = config ? config.documentErrorChance : 0.45f;
            if (UnityEngine.Random.value < docErrChance)
            {
                InjectDocumentMismatch(npc);
            }

            float contraChance = config ? config.contrabandChance : 0.35f;
            if (npc.isWantedSmuggler || UnityEngine.Random.value < contraChance)
            {
                int count = UnityEngine.Random.Range(1, Mathf.Min(3, 1 + currentDay / 2) + 1);
                for (int i = 0; i < count; i++)
                {
                    npc.contraband.Add(new ContrabandEntry
                    {
                        type = (ContrabandType)UnityEngine.Random.Range(1, 5),
                        stashLocationId = Pick(StashLocations),
                        discovered = false,
                        confiscated = false
                    });
                }
            }

            return npc;
        }

        private static DocumentField MakeField(DocumentFieldType type, string value)
        {
            return new DocumentField
            {
                fieldType = type,
                trueValue = value,
                displayedValue = value,
                isTampered = false
            };
        }

        private static void InjectDocumentMismatch(NPCData npc)
        {
            int choice = UnityEngine.Random.Range(0, 3);
            if (choice == 0)
            {
                var f = npc.passportFields.Find(x => x.fieldType == DocumentFieldType.ExpirationDate);
                if (f != null)
                {
                    f.displayedValue = $"202{UnityEngine.Random.Range(1, 5)}-{UnityEngine.Random.Range(1, 13):00}-{UnityEngine.Random.Range(1, 28):00}";
                    f.isTampered = true;
                }
            }
            else if (choice == 1)
            {
                var f = npc.passportFields.Find(x => x.fieldType == DocumentFieldType.RegistrationNumber);
                if (f != null)
                {
                    f.displayedValue = SwapRandomCharacter(f.trueValue);
                    f.isTampered = true;
                }
            }
            else
            {
                var f = npc.passportFields.Find(x => x.fieldType == DocumentFieldType.FullName);
                if (f != null)
                {
                    f.displayedValue = RemoveRandomLetter(f.trueValue);
                    f.isTampered = true;
                }
            }
        }

        private static string SwapRandomCharacter(string input)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 2) return input;
            var sb = new StringBuilder(input);
            int idx = UnityEngine.Random.Range(0, input.Length - 1);
            char tmp = sb[idx];
            sb[idx] = sb[idx + 1];
            sb[idx + 1] = tmp;
            return sb.ToString();
        }

        private static string RemoveRandomLetter(string input)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 4) return input;
            int idx = UnityEngine.Random.Range(1, input.Length - 1);
            return input.Remove(idx, 1);
        }

        private static string GeneratePassportNumber()
        {
            char a = (char)UnityEngine.Random.Range('A', 'Z' + 1);
            char b = (char)UnityEngine.Random.Range('A', 'Z' + 1);
            return $"{a}{b}-{UnityEngine.Random.Range(100000, 999999)}";
        }

        private static string GeneratePlateNumber()
        {
            char a = (char)UnityEngine.Random.Range('A', 'Z' + 1);
            char b = (char)UnityEngine.Random.Range('A', 'Z' + 1);
            return $"{a}{b} {UnityEngine.Random.Range(1000, 9999)}";
        }

        private static T Pick<T>(T[] arr) => arr[UnityEngine.Random.Range(0, arr.Length)];
    }
}
