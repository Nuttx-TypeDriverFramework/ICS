#ifndef __ICS_H723_BOOT_OPS_H
#define __ICS_H723_BOOT_OPS_H

#include <nuttx/typed/types.h>

/* Called once by the selected generated platform boot entry after LoadStatic. */
os_result ics_h723_boot_ops_register(void);

#endif
