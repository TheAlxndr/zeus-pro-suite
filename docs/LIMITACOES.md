# Limitações conhecidas

- **Bateria e sinal/conexão do fone ainda não são decifrados.** O dongle USB
  (modo wireless) abre um canal HID (usage page `0xFF00`) e os pacotes chegam
  normalmente, mas ninguém documentou publicamente o que cada byte desses
  pacotes significa — então o Zeus Pro ainda não sabe traduzir isso em "sinal
  fraco" ou "bateria em 40%".
- Sem suporte a Bluetooth: o app assume dongle USB ou fone com fio.
- Testado apenas em Windows 10/11 x64.
- O instalador não é assinado digitalmente (sem certificado de editor), então
  o SmartScreen do Windows avisa na primeira execução.

## Como ajudar a decifrar o sinal do dongle

Na aba **Geral** tem um card "Diagnóstico do dongle" mostrando o último pacote
bruto recebido (em hexadecimal) e um botão "Abrir pasta do log", que leva ao
arquivo `dongle.log` (fica em `%LOCALAPPDATA%\ZeusPro\`, gravado desde a
instalação do programa).

O jeito de decifrar é comparar pacotes em condições diferentes e ver quais
bytes mudam:

1. Com o fone ligado, perto do PC e com bateria alta, deixe o Zeus Pro aberto
   uns 10-20s e copie algumas linhas do `dongle.log`.
2. Repita afastando o fone até a conexão ficar ruim (ou quase cair).
3. Repita com o fone desligado (o canal deve continuar aberto, mas sem pacotes
   "vivos").
4. Repita em outro dia com a bateria bem baixa.

Em cada teste, salve um trecho do log (ou um print da tela de Diagnóstico).
Comparando os bytes entre os testes dá pra achar qual posição muda com sinal e
qual muda com bateria. Se achar o padrão, abra uma *issue* ou um
*pull request* com os exemplos — ou mande direto pra quem te ajudou a montar o
programa.
