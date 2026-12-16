using System;
using System.Collections.Generic;

namespace BorderCheck.Inspection
{
    public enum DocumentFieldType
    {
        FullName,
        BirthDate,
        Country,
        ExpirationDate,
        PassportNumber,
        EntryReason,
        RegistrationNumber,
        VehicleModel,
        CargoList,
        Stamp
    }

    public enum EntryReason
    {
        Work,
        Tourism,
        Visit,
        Trade,
        Transit
    }

    public enum ContrabandType
    {
        None,
        Cash,
        Alcohol,
        Tobacco,
        Drugs
    }

    public enum InspectionDecision
    {
        None,
        LetIn,
        TurnBack,
        Arrest
    }

    public enum InspectionRewardTier
    {
        Bad,
        Good,
        Perfect
    }

    [Serializable]
    public class DocumentField
    {
        public DocumentFieldType fieldType;
        public string displayedValue;
        public string trueValue;
        public bool isTampered;
    }

    [Serializable]
    public class ContrabandEntry
    {
        public ContrabandType type;
        public string stashLocationId; // e.g. "Trunk", "Hood", "CargoBox_1"
        public bool discovered;
        public bool confiscated;
    }

    [Serializable]
    public class NPCData
    {
        public string fullName;
        public string country;
        public string passportNumber;
        public string registrationNumber;
        public string vehicleModelId;
        public int vehicleColorIndex;
        public EntryReason entryReason;
        public bool isWantedSmuggler;
        public List<DocumentField> passportFields = new List<DocumentField>();
        public List<ContrabandEntry> contraband = new List<ContrabandEntry>();

        public bool HasAnyContraband => contraband != null && contraband.Count > 0;

        public bool HasAnyDocumentError
        {
            get
            {
                foreach (var f in passportFields)
                {
                    if (f.isTampered) return true;
                }
                return false;
            }
        }

        public InspectionDecision GetExpectedDecision()
        {
            if (HasAnyContraband || isWantedSmuggler) return InspectionDecision.Arrest;
            if (HasAnyDocumentError) return InspectionDecision.TurnBack;
            return InspectionDecision.LetIn;
        }
    }

    [Serializable]
    public class InspectionResult
    {
        public InspectionDecision playerDecision;
        public InspectionDecision expectedDecision;
        public int foundContrabandCount;
        public int totalContrabandCount;
        public int moneyDelta;
        public int xpEarned;
        public InspectionRewardTier tier;
    }
}
