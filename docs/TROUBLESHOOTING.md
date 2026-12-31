# When something goes wrong

What the box says and keeps when a shutter, the radio or the program fails. Nothing here is tested on hardware.

## Error messages

Each failure has a cause, explained in the [language of the settings](../config/README.md#settings): "Bedroom is not responding. Check its power, then try again." English replaces a missing file, an unknown language or a missing sentence. The messages of the debug console and of the script stay in French.

The answers of the shutters (Zigbee statuses) are translated into these causes, and each cause has a matching Alexa error type. Nothing speaks or shows them yet: that comes with Alexa. In a smart home skill, Alexa builds its own sentence from the type and does not say ours.

## Blocked shutters

The box compares where a shutter stops with the position it was asked for, and tells two cases apart: it never moved, or it stopped on the way. A stop or a new order from the box cancels the comparison, and so does a shutter that moves the other way.

The motor does not say who stopped it. A stop pressed on the wall remote therefore looks like an obstacle, and the sentence says so: "If nobody stopped this shutter, look for something in its way." A gap of 5 points or less counts as arrived.

A shutter that loses its power on the way says nothing. When no end of the move is seen after 60 seconds, the box asks it once, and then says that it is blocked or that it does not respond. For now these sentences only go to the debug console. Not tested on hardware.

## Error log

Unexpected errors, starts and stops are kept on the device in `I:\errors.log` and `I:\errors.old.log`, 16 KB at most in all. A start that does not follow a stop means a power cut or a crash. The log is printed on the debug console at each start and never leaves the device. A crash of nanoFramework itself leaves no error line, only the next start. Not tested on hardware.
