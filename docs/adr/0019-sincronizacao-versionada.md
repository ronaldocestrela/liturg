# ADR-0019: Sincronização versionada e histórico de conclusões

## Status

Aceito

## Contexto

Favoritos, preferências de tema e escala, passo atual do terço e histórico de conclusões devem convergir entre dispositivos autenticados na mesma conta, sem quebrar o uso offline nem sobrescrever silenciosamente dados mais novos no servidor.

## Decisão

- Cada documento sincronizável carrega **`version`** (inteiro longo, inicia em 0; o servidor incrementa a cada gravação aceita).
- Escrita (`PUT`) envia a versão que o cliente conhece. Se coincidir com a do servidor, grava e devolve a nova versão. Se o servidor estiver **à frente**, retorna `Result` com `ErrorType.Conflict` (HTTP **422**) e extensões `servidor` e `cliente` com as duas cópias e versões — **sem** aplicar a escrita.
- **Favoritos:** conjunto de ids de oração (strings).
- **Preferências:** tema (`pergaminho` / `vigilia` / `sistema`) e escala de leitura (`0.92`, `1.0`, `1.15`, `1.3`). **Háptica não sincroniza** (permanece só no aparelho).
- **Progresso do terço:** um registro versionado por par `(tipo de terço, conjunto de mistérios)` com índice do passo e flag de conclusão.
- **Conclusões:** log **append-only**; cada item tem `id` gerado no cliente. O servidor acrescenta ids ausentes e nunca remove entradas. Conflito de versão no log devolve 422 com as duas listas para mescla no cliente.
- Sem sessão, tudo permanece nos stores locais existentes; envio ocorre quando há token e rede.

## Consequências

- A UI deve resolver conflitos explicitamente (manter aparelho ou manter conta) antes de reenviar com a versão correta *(atualizado no cliente pelo [ADR-0029](0029-sincronizacao-automatica-mais-recente-no-login.md), que adota automaticamente os dados mais recentes do servidor sem painel manual de conflito)*.
- Validação de passo fora do roteiro permanece no cliente; o servidor persiste o estado recebido após versão válida.