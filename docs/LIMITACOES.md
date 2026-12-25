# Limitações conhecidas

- **Bateria e sinal/conexão do fone não são lidos.** O dongle USB (modo
  wireless) abre um canal HID (usage page `0xFF00`, pacotes de 13 bytes), mas
  nos testes feitos não recebemos nenhum pacote com dado de bateria ao ligar
  o fone — só a confirmação de que o canal abriu. Não existe documentação
  pública do protocolo desse dongle, então não arriscamos "advinhar" comandos
  que poderiam não fazer nada ou se comportar de forma inesperada.
- Sem suporte a Bluetooth: o app assume dongle USB ou fone com fio.
- Testado apenas em Windows 10/11 x64.
- O instalador não é assinado digitalmente (sem certificado de editor), então
  o SmartScreen do Windows avisa na primeira execução.

Se você descobrir o protocolo do dongle (por exemplo com o Wireshark + USBPcap
em outro software que leia a bateria), abra uma *issue* ou um *pull request*.
