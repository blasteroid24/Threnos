using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Threnos.Services;
using UnityEngine;
using UnityEngine.TestTools;

namespace Threnos.Tests
{
    /// <summary>
    /// Saves, loads and deletes at Unity's real services, in the environment for tests. It needs the internet, so it runs only when asked
    /// for by name: <c>-testFilter Threnos.Tests.RealAccountTests</c>.
    /// </summary>
    [Explicit]
    public sealed class RealAccountTests
    {
        private const string Text = "{\"fighters\":[{\"fighter\":\"marrow-quill\",\"echoWins\":3}]}";

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WhatWasSaved_IsThereAgain_UntilTheAccountIsDeleted()
        {
            var account = new PlayerAccount(new UnityGuest("test-account", TestContext.WriteLine));
            Assert.That(account.Number, Is.Null);
            yield return Until(account.SaveAsync(new Dictionary<string, string> { ["name"] = "482", ["record-abc"] = Text }));
            var number = account.Number;
            Assert.That(number, Is.Not.Empty);
            TestContext.WriteLine($"The number has {number.Length} letters.");

            // What is not in there stays as it was.
            yield return Until(account.SaveAsync(new Dictionary<string, string> { ["name"] = "483" }));
            Assert.That((account.Number, account.IsWithGoogle), Is.EqualTo((number, false)));
            var loading = account.LoadAsync();
            yield return Until(loading);
            Assert.That(loading.Result, Is.EquivalentTo(new Dictionary<string, string> { ["name"] = "483", ["record-abc"] = Text }));

            yield return Until(account.DeleteAsync());
            Assert.That(account.Number, Is.Null);
            var after = account.LoadAsync();
            yield return Until(after);
            Assert.That(after.Result, Is.Empty);
            Assert.That(account.Number, Is.Not.EqualTo(number), "It is another guest now.");
            yield return Until(account.DeleteAsync());
        }

        private static IEnumerator Until(Task task)
        {
            yield return new WaitUntil(() => task.IsCompleted);
            Assert.That(task.Exception, Is.Null);
        }
    }
}
