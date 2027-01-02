# Roadmap

Everything that can be done without the hardware comes first. The hardware is the last stretch. No dates.

**Done, in simulation**

- [x] Shutters and lights, groups, scenarios, schedules with the sun
- [x] Silent or blocked shutters, search of the network, error log, messages in French and English
- [x] C# side of the Zigbee module, an emulated chip, a simulated Zigbee network, load tests
- [x] Three ways to send an order, and a first round of optimizations

**Next, without hardware**

- [ ] Serial buffer: reproduce the lost answers in the tests, then work around them
- [ ] Compile `Domain` and `Application` with standard .NET too, to keep the way to nanoFramework v2 open
- [ ] What the button does, tested before it is wired
- [ ] Alexa: choose the kind of skill, then write the C# side

**Last, on the hardware**

- [ ] First of all, check that the Zigbee module can join the network of the shutters, without a reset. The rest depends on it
- [ ] Firmware of the module, in C
- [ ] Time from the network, button and Alexa on the box
- [ ] Performance measured again, and the default way to send chosen on real shutters
