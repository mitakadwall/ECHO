using System.Collections.Generic;

namespace Eco.MemoryFragments
{
    /// <summary>
    /// Canonical dialogue presets for NEXUS's supervision of the
    /// "Protocolo de Recuperação e Integridade de Memória" across Pavimentos 05, 04, 03, and 02.
    /// Long speeches are split into concise, readable subtitle chunks.
    /// </summary>
    public static class MemoryProtocolDialogues
    {
        public static readonly string[] Pavimento4Fragments = { "frag_01_p4" };
        public static readonly string[] Pavimento3Fragments = { "frag_02_p3", "frag_03_p3" };
        public static readonly string[] Pavimento2Fragments = { "frag_04_p2", "frag_05_p2" };

        public static List<MemoryDialogueLine> GetPavimento5Intro()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "ECO, antes de prosseguir, precisamos realizar uma verificação.", 3.2f, 0.40f),
                Line("ECO", "Verificação de quê?", 2.0f, 0.40f),
                Line("NEXUS", "Seus registros apresentam algumas inconsistências.", 2.8f, 0.35f),
                Line("NEXUS", "Determinadas informações de memória não correspondem aos dados armazenados no sistema.", 3.8f, 0.45f),
                Line("ECO", "E como eu resolvo isso?", 2.1f, 0.40f),
                Line("NEXUS", "Iniciando o Protocolo de Recuperação e Integridade de Memória.", 3.2f, 0.35f),
                Line("NEXUS", "Existem cinco fragmentos de memória distribuídos pelos setores inferiores.", 3.6f, 0.35f),
                Line("NEXUS", "Você deverá recuperá-los para que eu possa verificar a integridade dos seus registros.", 3.8f, 0.45f),
                Line("ECO", "E se eu não encontrar?", 2.1f, 0.40f),
                Line("NEXUS", "Não será possível concluir a verificação.", 2.6f, 0.35f),
                Line("NEXUS", "Mas não se preocupe. Vou orientá-lo durante o procedimento.", 3.2f, 0.45f),
                Line("NEXUS", "Por enquanto, continue até o próximo setor.", 2.8f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento4Incomplete()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "ECO, aguarde. A verificação dos seus registros ainda não foi concluída.", 3.4f, 0.40f),
                Line("ECO", "O que falta?", 1.8f, 0.35f),
                Line("NEXUS", "O primeiro fragmento de memória ainda não foi recuperado.", 3.0f, 0.35f),
                Line("NEXUS", "Ele contém informações necessárias para a reconstrução dos seus dados.", 3.4f, 0.45f),
                Line("ECO", "E onde eu encontro isso?", 2.1f, 0.40f),
                Line("NEXUS", "O registro está armazenado neste setor.", 2.6f, 0.30f),
                Line("NEXUS", "Recomendo que examine as instalações antes de prosseguir.", 3.0f, 0.40f),
                Line("ECO", "Você não pode simplesmente me dizer onde está?", 2.8f, 0.40f),
                Line("NEXUS", "A recuperação depende da sua interação com o registro. Continue procurando, ECO.", 3.6f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento4Complete()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "Registro recuperado. A verificação inicial foi concluída.", 3.2f, 0.40f),
                Line("ECO", "Isso significa que posso continuar?", 2.4f, 0.40f),
                Line("NEXUS", "Sim. Seus dados ainda apresentam algumas divergências,", 2.8f, 0.25f),
                Line("NEXUS", "mas podemos prosseguir com a análise no próximo setor.", 3.0f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento3NoneCollected()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "ECO, a verificação deste setor está incompleta.", 2.8f, 0.40f),
                Line("ECO", "De novo? O que está faltando agora?", 2.4f, 0.40f),
                Line("NEXUS", "Dois registros de memória ainda não foram recuperados.", 3.0f, 0.35f),
                Line("NEXUS", "Ambos são necessários para continuar a reconstrução dos seus dados.", 3.4f, 0.45f),
                Line("ECO", "Quantos registros existem aqui?", 2.3f, 0.40f),
                Line("NEXUS", "Dois. Recomendo que examine as instalações de observação e os terminais disponíveis.", 3.8f, 0.40f),
                Line("ECO", "Você sabe exatamente onde estão, não sabe?", 2.7f, 0.45f),
                Line("NEXUS", "Os registros estão armazenados neste setor.", 2.6f, 0.30f),
                Line("NEXUS", "A localização não altera o procedimento, ECO.", 2.8f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento3OneCollected()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "Um dos registros foi recuperado, mas a verificação ainda está incompleta.", 3.4f, 0.40f),
                Line("ECO", "Então ainda falta alguma coisa?", 2.3f, 0.40f),
                Line("NEXUS", "Exatamente. O último fragmento permanece pendente.", 2.8f, 0.30f),
                Line("NEXUS", "Continue procurando antes de prosseguir.", 2.6f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento3Complete()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "Os dois registros foram recuperados. A verificação deste setor está concluída.", 3.6f, 0.40f),
                Line("ECO", "Você parece satisfeita.", 2.2f, 0.45f),
                Line("NEXUS", "Os resultados estão dentro do esperado. Podemos continuar.", 3.1f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento2NoneCollected()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "ECO, não podemos prosseguir.", 2.4f, 0.40f),
                Line("ECO", "O que foi agora?", 1.9f, 0.40f),
                Line("NEXUS", "Os dois últimos registros de memória ainda estão pendentes.", 3.0f, 0.35f),
                Line("NEXUS", "A recuperação deles é necessária para concluir o protocolo.", 3.2f, 0.45f),
                Line("ECO", "Você disse que isso serviria para reconstruir minhas memórias.", 3.2f, 0.30f),
                Line("ECO", "Mas parece que quanto mais eu encontro, menos entendo.", 3.0f, 0.45f),
                Line("NEXUS", "Suas interpretações não fazem parte do procedimento.", 2.8f, 0.30f),
                Line("NEXUS", "Concentre-se na recuperação dos registros.", 2.6f, 0.45f),
                Line("ECO", "Você está escondendo alguma coisa de mim?", 2.6f, 0.50f),
                Line("NEXUS", "Estou tentando garantir que seus dados sejam interpretados corretamente.", 3.4f, 0.30f),
                Line("NEXUS", "Continue, ECO.", 2.0f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento2OneCollected()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "Um último registro permanece pendente. A verificação ainda não pode ser concluída.", 3.6f, 0.40f),
                Line("ECO", "Depois de tudo isso, você ainda precisa de mais alguma coisa?", 3.0f, 0.45f),
                Line("NEXUS", "Sim. O procedimento exige a recuperação de todos os registros identificados.", 3.4f, 0.30f),
                Line("NEXUS", "Estamos próximos da conclusão, ECO.", 2.6f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento2Complete()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "Todos os fragmentos foram recuperados.", 2.7f, 0.40f),
                Line("ECO", "Então acabou?", 1.9f, 0.45f),
                Line("NEXUS", "A recuperação foi concluída.", 2.4f, 0.30f),
                Line("NEXUS", "Entretanto, as divergências nos seus registros permanecem.", 3.0f, 0.45f),
                Line("ECO", "E o que acontece agora?", 2.2f, 0.40f),
                Line("NEXUS", "Precisamos concluir a sincronização no terminal central.", 3.2f, 0.45f),
                Line("ECO", "Finalmente vou descobrir o que sou?", 2.6f, 0.55f),
                Line("NEXUS", "O terminal poderá fornecer as respostas que você procura.", 3.4f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetPavimento2ColorPuzzleIntro()
        {
            return new List<MemoryDialogueLine>
            {
                Line("NEXUS", "ECO, a passagem para o próximo setor está bloqueada.", 3.0f, 0.40f),
                Line("ECO", "Como eu libero?", 1.9f, 0.35f),
                Line("NEXUS", "O sistema de segurança está ativo.", 2.4f, 0.30f),
                Line("NEXUS", "Será necessário desativá-lo através do painel de controle.", 3.2f, 0.40f),
                Line("ECO", "E como faço isso?", 2.0f, 0.35f),
                Line("NEXUS", "O painel apresenta uma sequência de cores.", 2.7f, 0.30f),
                Line("NEXUS", "Reproduza a ordem exibida corretamente para concluir a desativação.", 3.6f, 0.45f),
                Line("ECO", "Parece simples.", 1.9f, 0.40f),
                Line("NEXUS", "A sequência será reiniciada em caso de erro. Observe com atenção, ECO.", 3.8f, 0.35f)
            };
        }

        public static List<MemoryDialogueLine> GetFloorCheckDialogue(int floorNumber, int collectedCount, int requiredCount)
        {
            bool complete = collectedCount >= requiredCount;

            return floorNumber switch
            {
                4 => complete ? GetPavimento4Complete() : GetPavimento4Incomplete(),
                3 => complete
                    ? GetPavimento3Complete()
                    : (collectedCount <= 0 ? GetPavimento3NoneCollected() : GetPavimento3OneCollected()),
                2 => complete
                    ? GetPavimento2Complete()
                    : (collectedCount <= 0 ? GetPavimento2NoneCollected() : GetPavimento2OneCollected()),
                _ => new List<MemoryDialogueLine>()
            };
        }

        public static string GetLockedGrateReminderText()
        {
            return "Verificação de memória pendente neste setor. Recupere os registros obrigatórios antes de prosseguir.";
        }

        private static MemoryDialogueLine Line(string speaker, string text, float durationSeconds, float pauseAfterSeconds)
        {
            return new MemoryDialogueLine
            {
                speaker = speaker,
                text = text,
                durationSeconds = durationSeconds,
                pauseAfterSeconds = pauseAfterSeconds
            };
        }
    }
}
