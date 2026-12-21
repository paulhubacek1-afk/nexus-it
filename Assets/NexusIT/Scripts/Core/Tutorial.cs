using System.Linq;

namespace NexusIT.Core
{
    /// <summary>One step of the first-job guide. Keys are written as {E}, {F}, {R}; the game replaces them with the bound keys.</summary>
    public struct TutorialStep
    {
        public int index;      // 1-based
        public string text;
        public bool Active => text != null;
    }

    /// <summary>
    /// "Erste Schritte": a guide through the first repair, read off the game state alone (nothing is stored, so it
    /// works for loaded games and in co-op). It ends with the first delivered job.
    /// </summary>
    public static class Tutorial
    {
        public const int Steps = 8;

        public static TutorialStep Step(Simulation sim, int playerId = 0)
        {
            var s = sim.State;
            if (s.stats.jobsDelivered > 0 || s.company.bankrupt) return default;

            // The job to guide: one I am carrying, else one on the workbench, else the oldest accepted job.
            var open = s.jobs.Where(j => j.status == JobStatus.Accepted || j.status == JobStatus.Repaired).ToList();
            JobState job = null;
            ComputerState pc = null;
            foreach (var j in open)
            {
                var c = s.Computer(j.computerId);
                if (c == null) continue;
                int rank = c.area == SpotArea.Carried && c.carriedBy == playerId ? 0 : c.area == SpotArea.Workbench ? 1 : 2;
                int best = pc == null ? 9 : pc.area == SpotArea.Carried && pc.carriedBy == playerId ? 0 : pc.area == SpotArea.Workbench ? 1 : 2;
                if (rank < best) { job = j; pc = c; }
            }

            if (job == null)
                return open.Count > 0
                    ? Make(2, "Das Gerät ist unterwegs – gleich steht es im Eingangsregal.")
                    : Make(1, "Geh zum alten Büro-PC (Terminal) und drück {E}. Unter „Aufträge“ einen Auftrag annehmen.");

            if (pc.area == SpotArea.Intake)
                return Make(2, $"Der PC von {job.customer} steht im Eingangsregal: anschauen und mit {{E}} aufheben.");
            if (pc.area == SpotArea.Carried)
                return pc.carriedBy == playerId
                    ? Make(3, job.status == JobStatus.Repaired
                        ? "Jetzt zum Abholregal: freien Platz anschauen und mit {E} abstellen. Der Kunde zahlt sofort."
                        : "Trag den PC zur Werkbank: die Werkbank anschauen und mit {E} abstellen.")
                    : Make(3, "Ein Mitspieler trägt das Gerät gerade.");
            if (pc.area == SpotArea.Pickup) return default;

            // On the workbench.
            if (job.status == JobStatus.Repaired)
                return Make(8, "Funktionstest bestanden! PC mit {R} aufheben und ins Abholregal stellen ({E}).");
            if (!pc.osDiagnosed)
                return Make(4, "Diagnose: den PC anschauen und {F} halten. Der Stick zeigt, was kaputt ist.");

            var broken = pc.parts.FirstOrDefault(p => !p.IsEmpty && p.defective && p.diagnosed);
            // The cooler goes back on last: without a CPU it has nothing to hold on to.
            var empty = pc.parts.Where(p => p.IsEmpty).OrderBy(p => p.slot == PartType.Cooler ? 1 : 0).FirstOrDefault();
            if ((broken != null || empty != null) && !pc.caseOpen)
                return Make(5, "Seitenwand abschrauben: den PC anschauen und {E} halten.");
            if (broken != null && broken.slot == PartType.Cpu && pc.Slot(PartType.Cooler) is InstalledPart cool && !cool.IsEmpty)
                return Make(6, "Der Prozessor ist defekt, aber der CPU-Kühler sitzt darauf: erst den Kühler anschauen und mit {E} abnehmen.");
            if (broken != null)
                return Make(6, $"{PartTypeNames.German(broken.slot)} ist defekt: das Teil im offenen PC anschauen und mit {{E}} ausbauen.");
            if (empty != null)
            {
                bool have = s.inventory.Any(i => i.kind == ItemKind.Part && !i.KnownDefective && sim.Content.Part(i.defId)?.type == empty.slot);
                return have
                    ? Make(6, $"Neues Teil einbauen: den leeren Steckplatz ({PartTypeNames.German(empty.slot)}) anschauen und {{E}} drücken. {{R}} wählt ein anderes Teil.")
                    : Make(6, $"Dir fehlt ein Ersatzteil ({PartTypeNames.German(empty.slot)}). Am Terminal unter „Teile“ eins kaufen – es landet im Inventar.");
            }
            if (pc.os == OsState.Corrupted || pc.os == OsState.Missing)
                return Make(6, "Das Betriebssystem ist kaputt: die Werkbank-Tastatur anschauen und {E} halten (neu installieren).");
            if (pc.os == OsState.Infected)
                return Make(6, "Viren gefunden: die Werkbank-Tastatur anschauen und {F} halten (Virenscan, Antivirus-USB nötig).");
            if (pc.caseOpen)
                return Make(7, "Alles getauscht. Seitenwand wieder montieren: den PC anschauen und {E} halten.");
            return Make(7, "Funktionstest: den Netzschalter am PC anschauen und {E} drücken.");
        }

        static TutorialStep Make(int index, string text) => new TutorialStep { index = index, text = text };
    }
}
