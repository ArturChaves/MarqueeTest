using Microsoft.VisualStudio.TestTools.UnitTesting;

// Os testes de alocação medem a thread atual; rodar em série deixa os números estáveis.
[assembly: DoNotParallelize]
