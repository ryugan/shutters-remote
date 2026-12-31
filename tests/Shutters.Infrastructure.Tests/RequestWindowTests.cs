using System;
using System.Threading;
using nanoFramework.TestFramework;
using Shutters.Infrastructure.ZigbeeModule;

namespace Shutters.Tests.Infrastructure
{
    [TestClass]
    public class RequestWindowTests
    {
        private static string s_entries = "";

        /// <summary>Two slots let two requests in. The third one enters when a slot is given back, and takes it.</summary>
        [TestMethod]
        public void Enter_WaitsForAFreeSlot()
        {
            RequestWindow window = new(2);
            Assert.AreEqual(0, window.Enter());
            Assert.AreEqual(1, window.Enter());
            int slot = -1;
            Thread third = new(() => slot = window.Enter());
            third.Start();
            Thread.Sleep(50);
            Assert.AreEqual(-1, slot);

            window.Leave(0);
            third.Join();
            Assert.AreEqual(0, slot);
        }

        /// <summary>Two slots given back in a row wake two threads, not only the first one.</summary>
        [TestMethod]
        public void TwoFreeSlots_WakeTwoThreads()
        {
            RequestWindow window = new(2);
            window.Enter();
            window.Enter();
            Thread third = new(() => window.Enter());
            Thread fourth = new(() => window.Enter());
            third.Start();
            fourth.Start();
            Thread.Sleep(50);

            window.Leave(0);
            window.Leave(1);

            Assert.IsTrue(third.Join(2000));
            Assert.IsTrue(fourth.Join(2000));
        }

        /// <summary>
        /// A thread reads every device, one after the other. An order that arrives waits for one reading, not for all
        /// of them.
        /// </summary>
        [TestMethod]
        public void Enter_GoesBeforeTheOneWhoComesBack()
        {
            RequestWindow window = new(1);
            int slot = window.Enter();
            bool hasEntered = false;
            Thread order = new(() =>
            {
                int own = window.Enter();
                hasEntered = true;
                window.Leave(own);
            });
            order.Start();
            Thread.Sleep(50);

            window.Leave(slot);
            slot = window.Enter();
            bool wasFirst = hasEntered;
            window.Leave(slot);
            order.Join();

            Assert.IsTrue(wasFirst);
        }

        /// <summary>
        /// The one who wants to be alone waits for the request in progress, but goes before the ones that come later.
        /// They enter once it is over.
        /// </summary>
        [TestMethod]
        public void Alone_WaitsForTheOthersAndGoesFirst()
        {
            s_entries = "";
            RequestWindow window = new(2);
            int slot = window.Enter();
            Thread alone = new(() =>
            {
                window.EnterAlone();
                s_entries += "alone, ";
                Thread.Sleep(50);
                s_entries += "over, ";
                window.LeaveAlone();
            });
            Thread later = new(() =>
            {
                window.Enter();
                s_entries += "later, ";
            });
            alone.Start();
            Thread.Sleep(30);
            later.Start();
            Thread.Sleep(30);
            Assert.AreEqual("", s_entries);

            window.Leave(slot);
            Assert.IsTrue(alone.Join(2000));
            Assert.IsTrue(later.Join(2000));
            Assert.AreEqual("alone, over, later, ", s_entries);
        }

        /// <summary>Two lost requests both want to be alone: one after the other, and neither waits for ever.</summary>
        [TestMethod]
        public void BecomeAlone_ServesTwoRequestsInTurn()
        {
            RequestWindow window = new(2);
            Thread[] threads = new Thread[2];

            for (int i = 0; i < threads.Length; i++)
            {
                int slot = window.Enter();
                threads[i] = new Thread(() =>
                {
                    window.BecomeAlone(slot);
                    Thread.Sleep(20);
                    window.LeaveAlone();
                });
            }

            threads[0].Start();
            threads[1].Start();

            Assert.IsTrue(threads[0].Join(2000));
            Assert.IsTrue(threads[1].Join(2000));
            Assert.AreEqual(0, window.Enter());
        }

        /// <summary>
        /// Orders, readings and lost requests fight for one slot, then for two, many times. Nobody waits for ever: a
        /// wake-up lost once would stop the box until it restarts.
        /// </summary>
        [TestMethod]
        public void ManyThreads_AllFinish()
        {
            for (int size = 1; size <= 2; size++)
            {
                RequestWindow window = new(size);
                Thread[] threads = new Thread[4];
                int doneCount = 0;

                for (int i = 0; i < threads.Length; i++)
                {
                    int rank = i;
                    threads[i] = new Thread(() =>
                    {
                        for (int turn = 0; turn < 300; turn++)
                        {
                            int slot = window.Enter();

                            if (rank == 0 && turn % 10 == 0)
                            {
                                window.BecomeAlone(slot);
                                window.LeaveAlone();
                            }
                            else
                            {
                                Thread.Sleep(turn % 7 == 0 ? 1 : 0);
                                window.Leave(slot);
                            }
                        }

                        Interlocked.Increment(ref doneCount);
                    });
                    threads[i].Start();
                }

                foreach (Thread thread in threads)
                {
                    thread.Join(20000);
                }

                Assert.AreEqual(threads.Length, doneCount);
            }
        }

        /// <summary>A window without a slot would block everything for ever.</summary>
        [TestMethod]
        public void Constructor_RefusesZero()
        {
            Assert.ThrowsException(typeof(ArgumentOutOfRangeException), () => new RequestWindow(0));
        }
    }
}
